using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Sockets;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Protocol;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Services;
using pepperspray.ChatServer.Services.Events;
using pepperspray.Utils;
using pepperspray.SharedServices;
using pepperspray.Resources;
using pepperspray.Management;

namespace pepperspray.ChatServer
{

  internal class ChatManager: IDIService
  {
    internal World World;
    internal string Name = "pepperspray";
    internal string Monogram = "$";

    private Configuration config;
    private NameValidator nameValidator;
    private UserRoomService userRoomService;
    private GiftsService giftService;
    private HashSet<uint> managementDisconnecting = new HashSet<uint>();
    private readonly ManualResetEvent watchdogStop = new ManualResetEvent(false);
    private bool watchdogsStopped;
    private CIOReactor.CIOThread playerTimeoutWorker;
    private CIOReactor.CIOThread expelRecordsWorker;
    private CIOReactor.CIOThread danglingRoomWorker;

    private EventDispatcher dispatcher;

    private IDIService[] services;

    public void Inject()
    {
      Log.Information("ChatManager initializing");
      this.config = DI.Get<Configuration>();
      this.nameValidator = DI.Get<NameValidator>();
      this.userRoomService = DI.Get<UserRoomService>();
      this.giftService = DI.Get<GiftsService>();

      this.dispatcher = DI.Get<EventDispatcher>();

      var characterService = DI.Get<CharacterService>();
      this.services = new IDIService[]
      {
        this.userRoomService,
        this.giftService,

        DI.Get<ChatActionsAuthenticator>(),
        DI.Get<ServerPromptService>(),
        DI.Get<GroupService>(),
        DI.Get<LobbyService>(),

        DI.Get<LoginService>(),
        characterService,
      };

      this.nameValidator.ServerName = this.Monogram;
      this.World = new World();
      characterService.SetSessionDeletionGuard(this.ExecuteIfCharacterOffline);
      
      Log.Information("Loading permanent rooms ({count} total)", this.config.PermanentRooms.Count);
      this.userRoomService.LoadPermanentRooms();

      this.playerTimeoutWorker = CIOReactor.Spawn("playerTimeoutWatchdog", () =>
      {
        while (true)
        {
          if (this.watchdogStop.WaitOne(TimeSpan.FromSeconds(this.config.PlayerInactivityTimeout)))
          {
            break;
          }

          lock (this)
          {
            Log.Verbose("Checking players timeouts");

            try
            {
              var players = this.World.Players.ToArray();
              foreach (var handle in players)
              {
                this.CheckPlayerTimedOut(handle);
              }
            } catch (Exception e)
            {
              Log.Error("Caught exception in playerTimeoutWatchdog: {ex}", e);
            }
          }
        }
      });

      this.expelRecordsWorker = CIOReactor.Spawn("excelRecordsWatchdog", () =>
      {
        Log.Debug("Cleaning up expel records");

        while (true)
        {
#if !DEBUG
          var duration = TimeSpan.FromMinutes(10);
#else
          var duration = TimeSpan.FromSeconds(30);
#endif

          if (this.watchdogStop.WaitOne(duration))
          {
            break;
          }

          try
          {
            this.userRoomService.CleanupExpelRecords();
          }
          catch (Exception e)
          {
            Log.Error("Caught exception in excelRecordsWatchdog: {ex}", e);
          }
        }
      });

      this.danglingRoomWorker = CIOReactor.Spawn("danglingRoomWatchdog", () =>
      {
        while (true)
        {
#if !DEBUG
          var duration = TimeSpan.FromMinutes(3);
#else
          var duration = TimeSpan.FromSeconds(30);
#endif

          if (this.watchdogStop.WaitOne(duration))
          {
            break;
          }

          if (!this.config.DanglingRoom.Enabled)
          {
            continue;
          }

          Log.Debug("Cleaning up dangling rooms");
          try
          {
            this.userRoomService.CleanupDanglingRooms();
          }
          catch (Exception e)
          {
            Log.Error("Caught exception in danglingRoomWatchdog: {ex}", e);
          }
        }
      });
    }

    internal void StopBackgroundWorkers()
    {
      lock (this)
      {
        if (this.watchdogsStopped)
        {
          return;
        }

        this.watchdogsStopped = true;
      }

      // Wake all watchdogs immediately instead of waiting for their normal
      // sleep intervals (which can be several minutes in production).
      this.watchdogStop.Set();

      // Wait for each worker to leave its loop. Use a shared deadline so a
      // blocked maintenance operation cannot stall process shutdown forever.
      var deadline = DateTime.UtcNow.AddSeconds(6);
      var workers = new[]
      {
        this.playerTimeoutWorker,
        this.expelRecordsWorker,
        this.danglingRoomWorker
      };

      foreach (var worker in workers)
      {
        if (worker == null)
        {
          continue;
        }

        var remaining = deadline - DateTime.UtcNow;
        if (remaining <= TimeSpan.Zero || !worker.ManagedThread.Join(remaining))
        {
          Log.Warning("ChatManager watchdog {workerName} did not stop within the shutdown deadline.",
            worker.ManagedThread.Name);
        }
      }

      Log.Information("ChatManager background watchdog shutdown completed or reached its deadline.");
    }

    internal void Sink<T>(IPromise<T> promise)
    {
      if (promise == null)
      {
        return;
      }

      // Every fire-and-forget network operation must have an explicit rejection
      // handler. Otherwise failed writes can disappear without taking the
      // affected connection through its normal disconnect path.
      promise.Done(
        _ => { },
        exception => Log.Error("Unhandled asynchronous chat operation failed: {exception}", exception)
      );
    }

    internal PlayerHandle ConnectPlayer(CIOSocket socket)
    {
      var handle = new PlayerHandle(new EventStream(socket));
      Log.Information("Connecting player {hash}/{endpoint}", handle.Stream.ConnectionHash, handle.Stream.ConnectionEndpoint);
      this.Sink(handle.Stream.Write(Responses.Connected()));

      return handle;
    }

    internal Nothing ProcessMessage(PlayerHandle handle, Message msg)
    {
      var promise = this.dispatcher.Dispatch(handle, msg);
      if (promise != null)
      {
        this.Sink(promise);
      }

      return new Nothing();
    }

    internal void DrainOnlinePlayers(TimeSpan timeout)
    {
      PlayerHandle[] players;
      lock (this)
      {
        players = this.World.Players.ToArray();
      }

      if (players.Length == 0)
      {
        Log.Information("No authenticated CoreServer players require shutdown draining.");
        return;
      }

      // Do not dispose this wait handle on timeout: outstanding promise
      // callbacks may still signal it after the bounded wait has returned.
      var remaining = new CountdownEvent(players.Length);
      foreach (var player in players)
      {
        try
        {
          this.KickPlayer(player, "Server is shutting down").Done(
            _ => remaining.Signal(),
            exception =>
            {
              Log.Warning("Player shutdown operation failed for {player}: {exceptionType}",
                player.Digest, exception.GetType().Name);
              remaining.Signal();
            });
        }
        catch (Exception exception)
        {
          Log.Warning("Player shutdown operation could not start for {player}: {exceptionType}",
            player.Digest, exception.GetType().Name);
          remaining.Signal();
        }
      }

      if (!remaining.Wait(timeout))
      {
        Log.Warning("CoreServer shutdown drain timed out with {remainingCount} player operation(s) still pending.",
          remaining.CurrentCount);
      }
      else
      {
        Log.Information("CoreServer shutdown drain completed for {playerCount} authenticated player(s).",
          players.Length);
      }
    }

    internal IPromise<Nothing> KickPlayer(PlayerHandle handle, string reason = "")
    {
      Log.Information("Kicking player {player}/{hash}/{endpoint} due to {reason}, terminating shortly after",
        handle.Name,
        handle.Stream.ConnectionHash,
        handle.Stream.ConnectionEndpoint,
        reason);

      this.PlayerLoggedOff(handle);
      return handle.Terminate(new ErrorException("terminated", reason));
    }

    internal void DispatchEvent(ServerEvent ev) {
      ServerEvent.Dispatch(ev, this.services);
    }

    // Serialize destructive character operations with login/logout publication.
    // The callback executes while holding the same manager lock used by both
    // lifecycle transitions, closing the check-then-delete race.
    internal bool ExecuteIfCharacterOffline(uint characterId, Action operation)
    {
      if (operation == null)
      {
        return false;
      }

      lock (this)
      {
        var player = this.World.FindPlayerById(characterId);
        if (player != null && player.IsLoginActive())
        {
          return false;
        }

        operation();
        return true;
      }
    }

    internal void PlayerLoggedIn(PlayerHandle player)
    {
      lock (this)
      {
        // Login publication and logout must share the same manager lock. A
        // disconnect can otherwise dispatch PlayerLoggedOff before this
        // method adds the player, leaving an offline session in World.
        if (!player.IsLoginActive())
        {
          return;
        }

        // Do not dispatch login side effects for a second active session
        // using the same character name. Registration is serialized by this
        // manager lock with logout and all other login publications.
        var existing = this.World.FindPlayer(player.Name);
        if (existing != null && !Object.ReferenceEquals(existing, player) &&
            existing.IsLoginActive())
        {
          Log.Warning("Rejected login publication for {player}: another active session already owns this name.", player.Name);
          return;
        }

        if (!this.World.AddPlayer(player))
        {
          return;
        }

        Log.Information("Player {player} logged in, connection {hash}/{endpoint}", player.Digest, player.Stream.ConnectionHash, player.Stream.ConnectionEndpoint);
        try
        {
          this.DispatchEvent(new PlayerLoggedInEvent { Handle = player });
        }
        catch (Exception exception)
        {
          // A listener failure (for example, a failed MariaDB LastLogin write)
          // must not leave a partially initialized session published as online.
          Log.Error("Player login initialization failed for {player}: {exceptionType}",
            player.Digest, exception.GetType().Name);
          try
          {
            this.PlayerLoggedOff(player);
          }
          catch (Exception cleanupException)
          {
            Log.Error("Player login rollback reported listener failures for {player}: {exceptionType}",
              player.Digest, cleanupException.GetType().Name);
          }
          finally
          {
            this.World.RemovePlayer(player);
            this.Sink(player.Terminate(new ErrorException("login_initialization_failed",
              "The server could not initialize the player session.")));
          }
        }
      }
    }

    internal void PlayerLoggedOff(PlayerHandle player)
    {
      lock (this)
      {
        // Serialize the state transition, event dispatch and World removal
        // against login publication so the two lifecycle events stay ordered.
        if (!player.TryMarkLoggedOff())
        {
          return;
        }

        Log.Information("Player {digest} logged off (connection {hash}/{endpoint})", player.Digest, player.Stream.ConnectionHash, player.Stream.ConnectionEndpoint);
        try
        {
          this.DispatchEvent(new PlayerLoggedOffEvent { Handle = player });
        }
        finally
        {
          // A persistence/listener failure must not retain an offline handle.
          this.World.RemovePlayer(player);
        }
      }
    }

    internal bool CheckPlayerTimedOut(PlayerHandle handle)
    {
      var delta = DateTime.Now - handle.Stream.LastCommunicationDate;
      if (delta.TotalSeconds > this.config.PlayerInactivityTimeout)
      {
        Log.Information("Disconnecting player {player}/{hash}/{endpoint} due to time out (last heard of {delta} ago)",
          handle.Name,
          handle.Stream.ConnectionHash,
          handle.Stream.ConnectionEndpoint,
          delta);

        this.KickPlayer(handle, Strings.TIMED_OUT);
        return true;
      }

      return false;
    }

    internal bool CheckWorldMessagePermission(PlayerHandle sender)
    {
      var cost = this.config.Currency.WorldChatCost;
      var userCurrency = this.giftService.GetCurrency(sender.User);

      try
      {
        this.giftService.ChangeCurrency(sender.User, -cost);

        var message = String.Format(Strings.MESSAGE_TO_WORLD_HAS_BEEN_SENT, cost, userCurrency - cost);
        this.Sink(sender.Stream.Write(Responses.ServerDirectMessage(this, message)));

        return true;
      }
      catch (GiftsService.NotEnoughCurrencyException e)
      {
        this.Sink(sender.Stream.Write(Responses.ServerWorldMessage(this, String.Format(Strings.YOU_DONT_HAVE_COINS_TO_WRITE_IN_WORLD, cost, userCurrency))));

        return false;
      }
    }

    internal object GetManagementWorldSnapshot()
    {
      lock (this)
      {
        var players = this.World.Players.Where(player => player.IsLoggedIn).ToArray();
        var rooms = this.World.UserRooms.ToArray();
        var groups = players
          .Where(player => player.CurrentGroup != null)
          .Select(player => player.CurrentGroup.Identifier)
          .Distinct()
          .Count();

        return new
        {
          onlinePlayers = players.Length,
          activeRooms = rooms.Length,
          activeLobbies = this.World.Lobbies.Count,
          activeGroups = groups
        };
      }
    }

    internal object GetManagementPlayersSnapshot()
    {
      lock (this)
      {
        return this.World.Players
          .Where(player => player.IsLoggedIn)
          .Select(player => new
          {
            characterId = player.Id,
            characterName = player.Name,
            lobby = player.CurrentLobbyIdentifier,
            groupId = player.CurrentGroup != null ? (int?)player.CurrentGroup.Identifier : null
          })
          .ToArray();
      }
    }

    internal object GetManagementRoomsSnapshot()
    {
      lock (this)
      {
        return this.World.UserRooms
          .Select(room => new
          {
            identifier = room.Identifier,
            name = room.Name,
            ownerId = room.OwnerId,
            ownerName = room.OwnerName,
            access = room.Access.ToString(),
            onlinePlayers = room.NumberOfPlayers,
            permanent = room.IsPermanent,
            dangling = room.IsDangling
          })
          .ToArray();
      }
    }





    internal bool CloseManagementRoom(string identifier, out string error)
    {
      if (!this.userRoomService.TryCloseManagementRoom(identifier, out error, out var closePromise))
      {
        return false;
      }

      this.Sink(closePromise);
      return true;
    }

    // Toggle room priority while holding the same world lock used by room close/removal.
    // The lookup and mutation are one operation, so a stale room identifier cannot
    // mutate a room instance after it has been removed or replaced.
    internal bool ToggleManagementRoomPriority(string identifier, out bool prioritized, out string error)
    {
      prioritized = false;
      if (String.IsNullOrWhiteSpace(identifier) || identifier.Length > 128)
      {
        error = "invalid_room_identifier";
        return false;
      }

      lock (this)
      {
        var room = this.World.FindUserRoom(identifier);
        if (room == null)
        {
          error = "room_not_found";
          return false;
        }

        room.IsPrioritized = !room.IsPrioritized;
        prioritized = room.IsPrioritized;
        error = null;
        return true;
      }
    }

    internal object UpdateManagementRoomSettings(string identifier, ManagementRoomSettingsRequest request, out string error)
    {
      if (request == null)
      {
        error = "invalid_request";
        return null;
      }

      lock (this)
      {
        var room = this.World.FindUserRoom(identifier);
        if (room == null)
        {
          error = "room_not_found";
          return null;
        }

        if (room.IsPermanent)
        {
          error = "permanent_room_protected";
          return null;
        }

        if (request.IsMuted.HasValue) room.IsMuted = request.IsMuted.Value;
        if (request.IsPrioritized.HasValue) room.IsPrioritized = request.IsPrioritized.Value;
        if (request.SexAllowed.HasValue) room.IsSexAllowed = request.SexAllowed.Value;
        if (request.VisibilityRestricted.HasValue) room.IsVisibilityRestricted = request.VisibilityRestricted.Value;
        if (request.SlowmodeSeconds.HasValue)
        {
          room.SlowmodeInterval = TimeSpan.FromSeconds(request.SlowmodeSeconds.Value);
        }

        error = null;
        return new
        {
          identifier = room.Identifier,
          name = room.Name,
          muted = room.IsMuted,
          prioritized = room.IsPrioritized,
          sexAllowed = room.IsSexAllowed,
          visibilityRestricted = room.IsVisibilityRestricted,
          slowmodeSeconds = room.SlowmodeInterval.TotalSeconds
        };
      }
    }

    internal object GetManagementRoomSnapshot(string identifier)
    {
      if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 128)
      {
        return null;
      }

      lock (this)
      {
        var room = this.World.FindUserRoom(identifier);
        if (room == null)
        {
          return null;
        }

        return new
        {
          identifier = room.Identifier,
          name = room.Name,
          type = room.Type,
          ownerId = room.OwnerId,
          ownerName = room.OwnerName,
          ownerLastSeen = room.OwnerLastSeen,
          access = room.Access.ToString(),
          onlinePlayers = room.NumberOfPlayers,
          permanent = room.IsPermanent,
          semiPersistent = room.IsSemiPersistent,
          dangling = room.IsDangling,
          muted = room.IsMuted,
          slowmodeSeconds = room.SlowmodeInterval.TotalSeconds,
          sexAllowed = room.IsSexAllowed,
          prioritized = room.IsPrioritized,
          visibilityRestricted = room.IsVisibilityRestricted,
          hasRadio = !string.IsNullOrWhiteSpace(room.RadioURL),
          moderatorCount = room.ModeratorNames != null ? room.ModeratorNames.Length : 0
        };
      }
    }

    internal object GetManagementGroupsSnapshot()
    {
      lock (this)
      {
        return this.World.Players
          .Where(player => player.IsLoggedIn && player.CurrentGroup != null)
          .Select(player => player.CurrentGroup)
          .Distinct()
          .OrderBy(group => group.Identifier)
          .Select(group => new
          {
            identifier = group.Identifier,
            memberCount = group.Players.Count,
            members = group.Players
              .Where(member => member.IsLoggedIn)
              .Select(member => new
              {
                characterId = member.Id,
                characterName = member.Name
              })
              .ToArray()
          })
          .ToArray();
      }
    }

    internal bool RemoveManagementPlayerFromGroup(int groupId, uint characterId, out string error)
    {
      PlayerHandle player;
      Group targetGroup;
      IPromise<Nothing> updatePromise;

      lock (this)
      {
        targetGroup = this.World.FindGroup(groupId);
        if (targetGroup == null)
        {
          error = "group_not_found";
          return false;
        }

        player = this.World.FindPlayerById(characterId);
        if (player == null || !player.IsLoggedIn)
        {
          error = "player_not_online";
          return false;
        }

        if (!Object.ReferenceEquals(player.CurrentGroup, targetGroup) || !targetGroup.ContainsPlayer(player))
        {
          error = "player_not_in_group";
          return false;
        }

        // A removed member is moved into a fresh private group. JoinGroup uses
        // the normal protocol notifications for both the departing member and
        // the remaining group, preserving the game's existing wire contract.
        var groupService = DI.Get<GroupService>();
        var privateGroup = new Group(groupService.NextGroupIdentifier());
        updatePromise = groupService.JoinGroup(player, privateGroup);
      }

      this.Sink(updatePromise);
      error = null;
      return true;
    }

    internal object GetManagementGroupSnapshot(int groupId)
    {
      lock (this)
      {
        var group = this.World.FindGroup(groupId);
        if (group == null)
        {
          return null;
        }

        return new
        {
          identifier = group.Identifier,
          memberCount = group.Players.Count,
          members = group.Players
            .Where(member => member.IsLoggedIn)
            .Select(member => new
            {
              characterId = member.Id,
              characterName = member.Name,
              lobby = member.CurrentLobbyIdentifier
            })
            .ToArray()
        };
      }
    }




    internal object GetManagementPlayerSnapshot(uint characterId)
    {
      lock (this)
      {
        var player = this.World.FindPlayerById(characterId);
        if (player == null || !player.IsLoggedIn)
        {
          return null;
        }

        return new
        {
          characterId = player.Id,
          characterName = player.Name,
          sex = player.Sex,
          account = player.User == null ? null : new
          {
            id = player.User.Id,
            username = player.User.Username,
            status = player.User.Status
          },
          connectedAt = player.LoggedAt,
          sessionAgeSeconds = Math.Max(0, (DateTime.Now - player.LoggedAt).TotalSeconds),
          lobby = player.CurrentLobbyIdentifier,
          lobbyName = player.CurrentLobbyName,
          group = player.CurrentGroup == null ? null : new
          {
            identifier = player.CurrentGroup.Identifier,
            memberCount = player.CurrentGroup.Players.Count
          }
        };
      }
    }

    internal object GetManagementSessionsSnapshot()
    {
      lock (this)
      {
        var now = DateTime.Now;
        return this.World.Players
          .Where(player => player.IsLoggedIn)
          .Select(player => new
          {
            accountId = player.User != null ? (uint?)player.User.Id : null,
            username = player.User != null ? player.User.Username : null,
            characterId = player.Id,
            characterName = player.Name,
            connectedAt = player.LoggedAt,
            sessionAgeSeconds = Math.Max(0, (now - player.LoggedAt).TotalSeconds),
            idleSeconds = player.Stream != null
              ? Math.Max(0, (now - player.Stream.LastCommunicationDate).TotalSeconds)
              : (double?)null,
            lobby = player.CurrentLobbyIdentifier,
            groupId = player.CurrentGroup != null ? (int?)player.CurrentGroup.Identifier : null
          })
          .ToArray();
      }
    }



    internal bool DisconnectPlayerForManagement(uint characterId, string reason)
    {
      PlayerHandle player;
      lock (this)
      {
        player = this.World.FindPlayerById(characterId);
        if (player == null || !player.IsLoggedIn ||
          !this.managementDisconnecting.Add(characterId))
        {
          return false;
        }
      }

      try
      {
        // Do not hold the world lock while offline event listeners persist
        // character state. The reservation prevents duplicate concurrent kicks.
        this.Sink(this.KickPlayer(player, reason));
        return true;
      }
      finally
      {
        lock (this)
        {
          this.managementDisconnecting.Remove(characterId);
        }
      }
    }


  }
}
