using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Protocol;
using pepperspray.ChatServer.Services.Events;
using pepperspray.Utils;
using pepperspray.SharedServices;
using pepperspray.Resources;

namespace pepperspray.ChatServer.Services
{
  internal class LobbyService: IDIService, PlayerLoggedOffEvent.IListener
  {
    private TimeSpan WorldChatIntermessageInterval = TimeSpan.FromSeconds(5);
    private TimeSpan LobbyChatIntermessageInterval = TimeSpan.FromSeconds(1);

    private Configuration config;
    private ChatManager manager;
    private UserRoomService userRoomService;
    private ConcurrentDictionary<PlayerHandle, ConcurrentDictionary<string, DateTime>> chatPlayerDates = new ConcurrentDictionary<PlayerHandle, ConcurrentDictionary<string, DateTime>>();
    private sealed class MembershipVersion
    {
      internal long Value;
    }

    // Weak keys ensure disconnected PlayerHandle instances are not retained
    // solely by the version guard while delayed socket completions are pending.
    private ConditionalWeakTable<PlayerHandle, MembershipVersion> membershipVersions =
      new ConditionalWeakTable<PlayerHandle, MembershipVersion>();

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
      this.manager = DI.Get<ChatManager>();
      this.userRoomService = DI.Get<UserRoomService>();
    }

    public void PlayerLoggedOff(PlayerLoggedOffEvent ev)
    {
      if (ev == null || ev.Handle == null)
      {
        return;
      }

      // Do not retain disconnected PlayerHandle instances in the slowmode cache.
      this.chatPlayerDates.TryRemove(ev.Handle, out _);

      Lobby lobbyAtLogout;
      lock (this.manager)
      {
        // Capture the exact lobby associated with this logout transition.
        // Leave rechecks identity under the same world lock and will not clear
        // a newer lobby assignment if a reconnect/join races this callback.
        lobbyAtLogout = ev.Handle.CurrentLobby;
      }

      if (lobbyAtLogout != null)
      {
        this.manager.Sink(this.Leave(ev.Handle, lobbyAtLogout));
      }
    }

    internal bool PlayerCanJoinLobby(PlayerHandle player, Lobby lobby)
    {
      if (player == null || lobby == null)
      {
        return false;
      }

      if (player.AdminOptions.HasFlag(AdminFlags.RoomManagement))
      {
        return true;
      }

      if (lobby.IsUserRoom)
      {
        return this.userRoomService.PlayerCanJoinRoom(player, lobby.UserRoom);
      }
      else
      {
        return true;
      }
    }

    internal IPromise<Nothing> Join(PlayerHandle player, Lobby lobby)
    {
      // Validation runs before Process. Re-check access here so a room access,
      // friendship, or group change between those phases cannot authorize a
      // stale join.
      if (!this.PlayerCanJoinLobby(player, lobby))
      {
        Log.Warning("Rejected stale or unauthorized lobby join for {player} to {lobby}.",
          player.Digest, lobby.Identifier);
        return Nothing.Resolved();
      }

      PlayerHandle[] otherPlayers;
      lock (this.manager)
      {
        // A room/lobby may have been closed and its identifier reused after
        // validation. Never attach a player to an object no longer in World.
        if (!Object.ReferenceEquals(this.manager.World.FindLobby(lobby.Identifier), lobby))
        {
          Log.Warning("Rejected lobby join for {player}: lobby {lobby} is no longer current.",
            player.Digest, lobby.Identifier);
          return Nothing.Resolved();
        }

        if (lobby.IsUserRoom &&
            !Object.ReferenceEquals(this.manager.World.FindUserRoom(lobby.Identifier), lobby.UserRoom))
        {
          Log.Warning("Rejected lobby join for {player}: user room {lobby} is no longer current.",
            player.Digest, lobby.Identifier);
          return Nothing.Resolved();
        }

        if (Object.ReferenceEquals(player.CurrentLobby, lobby) && lobby.Players.Contains(player))
        {
          return Nothing.Resolved();
        }

        if (player.CurrentLobby != null)
        {
          player.CurrentLobby.RemovePlayer(player);
        }

        // Remove a stale duplicate before taking the notification snapshot.
        lobby.RemovePlayer(player);
        otherPlayers = lobby.Players.ToArray();
        lobby.AddPlayer(player);
        player.CurrentLobby = lobby;
        this.AdvanceMembershipVersionUnderWorldLock(player);
      }

      var notifyExistingAboutNew = otherPlayers.Select(a => a.Stream.Write(Responses.NewPlayer(player)));
      var notifyNewAboutExisting = otherPlayers.Select(a => player.Stream.Write(Responses.NewPlayer(a)));

      Log.Information("Player {sender} joined lobby {id}, total {total} players.", player.Digest, lobby.Identifier, otherPlayers.Length);
      this.manager.DispatchEvent(new PlayerJoinedLobbyEvent { Handle = player, Lobby = lobby });

      return player.Stream.Write(Responses.JoinedRoom(lobby))
        .Then(a => new CombinedPromise<Nothing>(notifyExistingAboutNew))
        .Then(a => new CombinedPromise<Nothing>(notifyNewAboutExisting))
      as IPromise<Nothing>;
    }

    internal IPromise<Nothing> Leave(PlayerHandle player, Lobby lobby)
    {
      if (lobby == null)
      {
        return Nothing.Resolved();
      }

      bool wasMember;
      bool wasCurrentLobby;
      long leaveVersion;
      PlayerHandle[] remainingPlayers;
      lock (this.manager)
      {
        wasMember = lobby.Players.Contains(player);
        wasCurrentLobby = Object.ReferenceEquals(player.CurrentLobby, lobby);

        // A delayed leave for an old lobby must not clear a newer lobby
        // assignment established by a concurrent join.
        lobby.RemovePlayer(player);
        if (wasCurrentLobby)
        {
          player.CurrentLobby = null;
        }

        if (wasMember || wasCurrentLobby)
        {
          leaveVersion = this.AdvanceMembershipVersionUnderWorldLock(player);
        }
        else
        {
          leaveVersion = this.GetMembershipVersionUnderWorldLock(player);
        }

        // Snapshot recipients at the same transition that removes membership.
        remainingPlayers = lobby.Players.ToArray();

        // Do not let a stale lobby instance remove a replacement with the
        // same identifier from the world registry.
        if (Object.ReferenceEquals(this.manager.World.FindLobby(lobby.Identifier), lobby) &&
            lobby.Players.Count == 0)
        {
          this.manager.World.RemoveLobby(lobby);
        }
      }

      if (!wasMember && !wasCurrentLobby)
      {
        return Nothing.Resolved();
      }

      Log.Information("Player {sender} leaving lobby {id}", player.Digest, lobby.Identifier);
      this.manager.DispatchEvent(new PlayerLeftLobbyEvent { Handle = player, Lobby = lobby });

      var notify = wasMember
        ? new CombinedPromise<Nothing>(remainingPlayers.Select(other => other.Stream.Write(Responses.PlayerLeave(player))))
        : Nothing.Resolved();

      return notify.Then(_ =>
      {
        // A later membership transition (including join followed by leave)
        // invalidates this completion even if CurrentLobby is null again.
        lock (this.manager)
        {
          if (this.GetMembershipVersionUnderWorldLock(player) != leaveVersion ||
              player.CurrentLobby != null)
          {
            return Nothing.Resolved();
          }
        }

        return player.Stream.Write(Responses.JoinedLobby());
      });
    }

    private long AdvanceMembershipVersionUnderWorldLock(PlayerHandle player)
    {
      var version = this.membershipVersions.GetOrCreateValue(player);
      version.Value = version.Value == Int64.MaxValue ? 1 : version.Value + 1;
      return version.Value;
    }

    private long GetMembershipVersionUnderWorldLock(PlayerHandle player)
    {
      MembershipVersion version;
      return this.membershipVersions.TryGetValue(player, out version) ? version.Value : 0;
    }

    // Room lifecycle operations also detach lobby members. They must advance
    // the same generation so an older asynchronous Leave cannot publish a
    // stale out-of-lobby response after a room close or expulsion.
    internal void InvalidateMembershipUnderWorldLock(PlayerHandle player)
    {
      if (player != null)
      {
        this.AdvanceMembershipVersionUnderWorldLock(player);
      }
    }

    internal IPromise<Nothing> NotifyLobbyAboutLeavingPlayer(PlayerHandle player, Lobby lobby)
    {
      PlayerHandle[] lobbyPlayers = new PlayerHandle[] { };

      lock (this.manager)
      {
        lobbyPlayers = lobby.Players.ToArray();
      }

      if (lobbyPlayers.Count() > 0)
      {
        return new CombinedPromise<Nothing>(lobbyPlayers.Select(b => b.Stream.Write(Responses.PlayerLeave(player))));
      }
      else
      {
        return Nothing.Resolved();
      }
    }

    internal bool CheckSlowmodeTimer(Lobby lobby, PlayerHandle handle)
    {
      var canModerate = handle.AdminOptions.HasFlag(AdminFlags.ChatManagement);
      if (lobby.IsUserRoom && this.userRoomService.PlayerCanModerateRoom(handle, lobby.UserRoom))
      {
        canModerate = true;
      }

      if (canModerate)
      {
        return true;
      }

      if (lobby.IsUserRoom && lobby.UserRoom.IsMuted)
      {
        this.manager.Sink(handle.Stream.Write(Responses.ServerLocalMessage(this.manager, Strings.SORRY_CHAT_IS_MUTED)));
        return false;
      }

      var interval = lobby.UserRoom?.SlowmodeInterval ?? this.LobbyChatIntermessageInterval;
      if (this.checkSlowmodeTimer(lobby.Identifier, handle, interval))
      {
        return true;
      }
      else
      {
        this.manager.Sink(handle.Stream.Write(Responses.ServerLocalMessage(this.manager, String.Format(Strings.TOO_FAST_CHAT_IS_IN_SLOWMODE, interval.TotalSeconds))));
        return false;
      }
    }

    internal bool CheckSlowmodeTimerInWorld(PlayerHandle handle)
    {
      if (handle.AdminOptions.HasFlag(AdminFlags.ChatManagement))
      {
        return true;
      }

      if (this.checkSlowmodeTimer("world", handle, this.WorldChatIntermessageInterval))
      {
        return true;
      }
      else
      {
        this.manager.Sink(handle.Stream.Write(Responses.ServerWorldMessage(this.manager, String.Format(Strings.TOO_FAST_CHAT_IS_IN_SLOWMODE, this.WorldChatIntermessageInterval))));
        return false;
      }
    }

    private bool checkSlowmodeTimer(string identifier, PlayerHandle handle, TimeSpan interval)
    {
      var dateTimes = this.chatPlayerDates.GetOrAdd(
        handle,
        _ => new ConcurrentDictionary<string, DateTime>());

      // A read-then-write check lets two concurrent messages pass slowmode
      // together. Use TryAdd/TryUpdate so only one request can claim a slot.
      while (true)
      {
        var now = DateTime.UtcNow;
        if (!dateTimes.TryGetValue(identifier, out DateTime previous))
        {
          if (dateTimes.TryAdd(identifier, now))
          {
            return true;
          }

          continue;
        }

        if ((now - previous) <= interval)
        {
          return false;
        }

        if (dateTimes.TryUpdate(identifier, now, previous))
        {
          return true;
        }
      }
    }
  }
}
