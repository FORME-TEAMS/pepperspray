using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Services.Events;
using pepperspray.SharedServices;
using pepperspray.ChatServer.Protocol;
using pepperspray.Utils;

namespace pepperspray.ChatServer.Services
{
  internal class UserRoomService: IDIService, PlayerLoggedInEvent.IListener, PlayerLoggedOffEvent.IListener
  {
    private class ExpelRecord
    {
      internal uint UserId;
      internal UserRoom UserRoom;
      internal DateTime UntilDate;

      internal bool HasExpired()
      {
        return DateTime.UtcNow >= this.UntilDate;
      }
    }

    private ChatManager server;
    private FriendsService friendsService;
    private CharacterService characterService;
    private LobbyService lobbyService;
    private Configuration config;

    private Dictionary<uint, List<ExpelRecord>> expelRecords = new Dictionary<uint, List<ExpelRecord>>();

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
      this.server = DI.Get<ChatManager>();
      this.characterService = DI.Get<CharacterService>();
      this.friendsService = DI.Get<FriendsService>();
      this.lobbyService = DI.Get<LobbyService>();
    }

    internal bool PlayerCanJoinRoom(PlayerHandle player, UserRoom room)
    {
      lock(this)
      {
        if (this.expelRecords.ContainsKey(player.User.Id))
        {
          foreach (var record in this.expelRecordsFor(player.User.Id))
          {
            if (Object.ReferenceEquals(record.UserRoom, room) && !record.HasExpired())
            {
              return false;
            }
          }
        }
      }

      switch (room.Access)
      {
        case UserRoom.AccessType.ForAll:
          return true;
        case UserRoom.AccessType.ForFriends:
          try
          {
            var character = this.characterService.Find(room.OwnerId);

            return player.Id == room.OwnerId || this.friendsService.GetFriendIDs(character).Contains(player.Character.Id);
          }
          catch (CharacterService.NotFoundException)
          {
            return false;
          }
        case UserRoom.AccessType.ForGroup:
          // Both group references must be live and identical. In particular,
          // two null CurrentGroup values must never grant room access.
          lock (this.server)
          {
            if (!Object.ReferenceEquals(this.server.World.FindUserRoom(room.Identifier), room))
            {
              return false;
            }

            var owner = this.server.World.FindPlayerById(room.OwnerId);
            return owner != null &&
              player.CurrentGroup != null &&
              owner.CurrentGroup != null &&
              Object.ReferenceEquals(player.CurrentGroup, owner.CurrentGroup);
          }
        default:
          return false;
      }
    }

    internal bool PlayerCanModerateRoom(PlayerHandle player, UserRoom room)
    {
      if (room.OwnerId == player.Id || player.AdminOptions.HasFlag(AdminFlags.RoomManagement))
      {
        return true;
      }
      else
      {
        return room.ModeratorNames.Contains(player.Name);
      }
    }

    internal string CleanupName(string name)
    {
      return name.Replace('=', ' ').Replace('|', ' ').Replace('+', ' ');
    }

    internal IPromise<Nothing> OpenRoom(UserRoom room)
    {
      lock (this.server)
      {
        // Never replace a live room with the same identifier. Validation and
        // processing are separate phases, so this check must be repeated here
        // while holding the world lock.
        if (this.server.World.FindUserRoom(room.Identifier) != null)
        {
          Log.Warning("Rejected duplicate user room identifier {identifier} from {owner}", room.Identifier, room.OwnerName);
          return Nothing.Resolved();
        }

        this.server.World.AddUserRoom(room);
      }

      return Nothing.Resolved();
    }

    internal IPromise<Nothing> CloseRoom(UserRoom room)
    {
      PlayerHandle[] lobbyPlayers;
      lock (this.server)
      {
        if (room == null ||
            !Object.ReferenceEquals(this.server.World.FindUserRoom(room.Identifier), room))
        {
          Log.Warning("Ignoring stale close request for user room {identifier}", room != null ? room.Identifier : "INVALID");
          return Nothing.Resolved();
        }

        lobbyPlayers = this.CloseRoomUnderWorldLock(room);
      }

      // Detach membership under the world lock, but never start socket writes
      // while holding it.
      return lobbyPlayers.Length > 0
        ? new CombinedPromise<Nothing>(lobbyPlayers.Select(player =>
            player.Stream.Write(Responses.UserRoomClosed(room))))
        : Nothing.Resolved();
    }

    private PlayerHandle[] CloseRoomUnderWorldLock(UserRoom room)
    {
      var lobby = room.Lobby;
      PlayerHandle[] lobbyPlayers = new PlayerHandle[] { };

      if (lobby != null)
      {
        lobbyPlayers = lobby.Players.ToArray();
        foreach (var player in lobbyPlayers)
        {
          lobby.RemovePlayer(player);
          if (Object.ReferenceEquals(player.CurrentLobby, lobby))
          {
            player.CurrentLobby = null;
          }

          this.lobbyService.InvalidateMembershipUnderWorldLock(player);
        }

        if (Object.ReferenceEquals(this.server.World.FindLobby(lobby.Identifier), lobby))
        {
          this.server.World.RemoveLobby(lobby);
        }
      }

      this.server.World.RemoveUserRoom(room);
      room.Lobby = null;
      return lobbyPlayers;
    }

    internal bool TryCloseManagementRoom(string identifier, out string error, out IPromise<Nothing> notification)
    {
      return this.TryCloseRoom(identifier, true, out error, out notification);
    }

    internal bool TryCloseAdminRoom(string identifier, out string error, out IPromise<Nothing> notification)
    {
      return this.TryCloseRoom(identifier, false, out error, out notification);
    }

    private bool TryCloseRoom(string identifier, bool protectPermanent, out string error, out IPromise<Nothing> notification)
    {
      UserRoom room;
      PlayerHandle[] lobbyPlayers;

      lock (this.server)
      {
        room = this.server.World.FindUserRoom(identifier);
        if (room == null)
        {
          error = "room_not_found";
          notification = Nothing.Resolved();
          return false;
        }

        if (protectPermanent && room.IsPermanent)
        {
          error = "permanent_room_protected";
          notification = Nothing.Resolved();
          return false;
        }

        lobbyPlayers = this.CloseRoomUnderWorldLock(room);
      }

      // Membership is detached atomically with room removal; socket writes
      // remain outside the world lock.
      notification = lobbyPlayers.Length > 0
        ? new CombinedPromise<Nothing>(lobbyPlayers.Select(player =>
            player.Stream.Write(Responses.UserRoomClosed(room))))
        : Nothing.Resolved();

      error = null;
      return true;
    }

    internal IPromise<Nothing> ListRooms(PlayerHandle sender)
    {
      var list = new List<UserRoom>();

      List<UserRoom> rooms;
      lock (this.server)
      {
        rooms = new List<UserRoom>(this.server.World.UserRooms);
      }

      foreach (var room in rooms)
      {
        if (this.PlayerCanJoinRoom(sender, room))
        {
          list.Add(room);
        }
      }

      list.Sort((a, b) => a.IsPermanent.CompareTo(b.IsPermanent));

      return sender.Stream.Write(Responses.UserRoomList(list));
    }

    internal void LoadPermanentRooms()
    {
      List<Configuration.PermanentRoom> pendingRooms = new List<Configuration.PermanentRoom>(this.config.PermanentRooms);
      IEnumerable<UserRoom> existingRooms;
      lock(this.server)
      {
        existingRooms = new List<UserRoom>(this.server.World.UserRooms.Where((r) => r.IsPermanent));
      }

      foreach (var existingRoom in existingRooms)
      {
        var permanentRoom = pendingRooms.Find((r) => r.Identifier == existingRoom.Identifier);

        Character ownerCharacter = null;
        if (permanentRoom != null)
        {
          try
          {
            ownerCharacter = this.characterService.Find(permanentRoom.Owner);
          }
          catch (CharacterService.NotFoundException)
          {
            Log.Warning("Failed to reload permanent room: character {name} not found, existing room will be closed!", permanentRoom.Owner);
          }
        }

        if (permanentRoom != null && ownerCharacter != null)
        {
          bool updated = false;
          lock (this.server)
          {
            // The room may have been closed/replaced since the initial snapshot.
            // Only mutate the exact instance that is still registered.
            if (Object.ReferenceEquals(
                this.server.World.FindUserRoom(existingRoom.Identifier), existingRoom))
            {
              Log.Debug("Updating existing permanent user room {identifier}", existingRoom.Identifier);

              existingRoom.Name = permanentRoom.Name;
              existingRoom.Identifier = permanentRoom.Identifier;
              existingRoom.ModeratorNames = permanentRoom.Moderators;
              existingRoom.OwnerName = permanentRoom.Owner;
              existingRoom.OwnerId = ownerCharacter.Id;
              existingRoom.RadioURL = permanentRoom.RadioURL;
              existingRoom.Prompt = permanentRoom.Prompt;
              existingRoom.IsPermanent = true;

              if (existingRoom.Lobby != null)
              {
                existingRoom.Lobby.RadioURL = permanentRoom.RadioURL;
              }

              updated = true;
            }
          }

          if (updated)
          {
            pendingRooms.Remove(permanentRoom);
          }
        }
        else
        {
          Log.Debug("Removing existing user room {identifier}", existingRoom.Identifier);
          // CloseRoom owns the world-lock boundary and sends notifications only
          // after releasing it. Wrapping it in an outer lock would defeat that.
          this.server.Sink(this.CloseRoom(existingRoom));
        }
      }

      foreach (var permanentRoom in pendingRooms)
      {
        Character ownerCharacter;
        try
        {
          ownerCharacter = this.characterService.Find(permanentRoom.Owner);
          Log.Debug("Creating new permanent user room {identifier}", permanentRoom.Identifier);

          var room = new UserRoom
          {
            Name = permanentRoom.Name,
            Identifier = permanentRoom.Identifier,
            Type = "house",
            Access = UserRoom.AccessType.ForAll,
            OwnerName = permanentRoom.Owner,
            OwnerId = ownerCharacter.Id,
            ModeratorNames = permanentRoom.Moderators,
            RadioURL = permanentRoom.RadioURL,
            Prompt = permanentRoom.Prompt,
            SlowmodeInterval = this.config.LocalChatIntermessageInterval,
            IsPermanent = true,
            IsPrioritized = true
          };

          lock (this.server)
          {
            this.server.World.AddUserRoom(room);
          }
        }
        catch (CharacterService.NotFoundException)
        {
          Log.Warning("Failed to load permanent room: character {name} not foundt!", permanentRoom.Owner);
        }
      }
    }

    internal IPromise<Nothing> ExpellAll(UserRoom userRoom)
    {
      Log.Debug("Expelling everyone from user room {identifier}", userRoom.Identifier);
      PlayerHandle[] lobbyPlayers = new PlayerHandle[] { };

      lock (this.server)
      {
        var lobby = this.server.World.FindLobby(userRoom.Identifier);
        if (lobby != null)
        {
          lobbyPlayers = lobby.Players.ToArray();
        }
      }

      return new CombinedPromise<Nothing>(lobbyPlayers.Select(a => a.Stream.Write(Responses.UserRoomClosed(userRoom))));
    }

    internal IPromise<Nothing> ExpelPlayer(PlayerHandle player, UserRoom userRoom, TimeSpan duration)
    {
      // The expulsion list is protected by this service's lock, not the
      // world lock. Keep it consistent with PlayerCanJoinRoom and cleanup.
      lock (this)
      {
        this.expelRecordsFor(player.User.Id).Add(new ExpelRecord
        {
          UserId = player.User.Id,
          UserRoom = userRoom,
          UntilDate = DateTime.UtcNow + duration,
        });
      }

      PlayerHandle[] remainingPlayers = new PlayerHandle[] { };
      bool wasRemoved = false;
      lock (this.server)
      {
        var lobby = player.CurrentLobby;
        if (lobby != null &&
            Object.ReferenceEquals(lobby.UserRoom, userRoom) &&
            Object.ReferenceEquals(this.server.World.FindUserRoom(userRoom.Identifier), userRoom) &&
            Object.ReferenceEquals(this.server.World.FindLobby(lobby.Identifier), lobby))
        {
          player.CurrentLobby = null;
          lobby.RemovePlayer(player);
          this.lobbyService.InvalidateMembershipUnderWorldLock(player);
          remainingPlayers = lobby.Players.ToArray();
          wasRemoved = true;
        }
      }

      if (!wasRemoved)
      {
        Log.Debug("Player {name} is not currently in the target room ({identifier}), only expulsion timer added", player.Digest, userRoom.Identifier);
        return Nothing.Resolved();
      }

      var promises = remainingPlayers
        .Select(other => other.Stream.Write(Responses.PlayerLeave(player)))
        .ToList();
      promises.Add(player.Stream.Write(Responses.UserRoomClosed(userRoom)));
      return new CombinedPromise<Nothing>(promises);
    }

    public void PlayerLoggedIn(PlayerLoggedInEvent ev)
    {
      lock(this.server)
      {
        var room = this.server.World.FindUserRoom(ev.Handle);
        if (room != null && room.IsDangling)
        {
          Log.Information("Player {player} logged back, room {identifier} is no longer dangling", ev.Handle.Digest, room.Identifier);
          room.IsDangling = false;
        }
      }
    }

    public void PlayerLoggedOff(PlayerLoggedOffEvent ev)
    {
      UserRoom room;
      bool closeRoom = false;
      lock(this.server)
      {
        room = this.server.World.FindUserRoom(ev.Handle);

        if (room != null && !room.IsSemiPersistent && !room.IsPermanent)
        {
          closeRoom = true;
        }
        else if (room != null)
        {
          room.OwnerLastSeen = DateTime.UtcNow;
          if (room.IsSemiPersistent)
          {
            Log.Information("Player {player} logged off and left his room {identifier} dangling", ev.Handle.Digest, room.Identifier);
            room.IsDangling = true;
          }
        }
      }

      // CloseRoom takes the world lock and starts notifications after it has
      // released that lock. Do not wrap it in the outer lifecycle lock.
      if (closeRoom)
      {
        this.server.Sink(this.CloseRoom(room));
      }
    }

    internal void CleanupExpelRecords()
    {
      lock(this)
      {
        // Iterate over a snapshot because empty per-account buckets are also
        // removed. This keeps the cache bounded after many distinct expulsions.
        foreach (var entry in this.expelRecords.ToArray())
        {
          foreach (var record in new List<ExpelRecord>(entry.Value))
          {
            if (record.HasExpired())
            {
              Log.Verbose("Cleanup - removing expel record of {id} at {userroom} - expired", entry.Key, record.UserRoom.Identifier);
              entry.Value.Remove(record);
            }
          }

          if (entry.Value.Count == 0)
          {
            this.expelRecords.Remove(entry.Key);
          }
        }
      }
    }

    internal void CleanupDanglingRooms()
    {
      List<UserRoom> userRooms;
      lock (this.server)
      {
        userRooms = new List<UserRoom>(this.server.World.UserRooms);
      }

      foreach (var userRoom in userRooms)
      {
        // Re-check dangling state and expiry atomically with room removal.
        // An owner may log back in after the initial snapshot was taken.
        this.server.Sink(this.CloseDanglingRoomIfExpired(userRoom, DateTime.UtcNow));
      }
    }

    private IPromise<Nothing> CloseDanglingRoomIfExpired(UserRoom room, DateTime now)
    {
      PlayerHandle[] lobbyPlayers;
      DateTime ownerLastSeen;
      TimeSpan elapsed;

      lock (this.server)
      {
        if (room == null ||
            !Object.ReferenceEquals(this.server.World.FindUserRoom(room.Identifier), room) ||
            !room.IsDangling)
        {
          return Nothing.Resolved();
        }

        ownerLastSeen = room.OwnerLastSeen;
        elapsed = now - ownerLastSeen;
        if (elapsed <= this.config.DanglingRoom.Timeout)
        {
          return Nothing.Resolved();
        }

        Log.Debug("Room {identifier} is dangling and owner last seen on {date} ({ago} ago) - closing",
          room.Identifier, ownerLastSeen, elapsed);
        lobbyPlayers = this.CloseRoomUnderWorldLock(room);
      }

      // Never start socket writes while holding the world lock.
      return lobbyPlayers.Length > 0
        ? new CombinedPromise<Nothing>(lobbyPlayers.Select(player =>
            player.Stream.Write(Responses.UserRoomClosed(room))))
        : Nothing.Resolved();
    }

    private List<ExpelRecord> expelRecordsFor(uint id)
    {
      lock (this)
      {
        List<ExpelRecord> list;
        if (this.expelRecords.TryGetValue(id, out list))
        {
          return list;
        }
        else
        {
          list = new List<ExpelRecord>();
          this.expelRecords[id] = list;
          return list;
        }
      }
    }
  }
}
