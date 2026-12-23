using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.SharedServices;

namespace pepperspray.ChatServer.Game
{
  internal class World
  {
    private Dictionary<string, UserRoom> userRooms = new Dictionary<string, UserRoom>();
    private Dictionary<string, PlayerHandle> players = new Dictionary<string, PlayerHandle>();

    internal Dictionary<string, Lobby> Lobbies = new Dictionary<string, Lobby>();

    internal IEnumerable<PlayerHandle> Players { get { return this.players.Values;  } }
    internal IEnumerable<UserRoom> UserRooms
    {
      get { return this.userRooms.Values; }
    }

    internal Lobby FindLobby(string identifier)
    {
      Lobby lobby = null;
      this.Lobbies.TryGetValue(identifier, out lobby);
      return lobby;
    }

    internal Lobby FindOrCreateLobby(string identifier)
    {
      if (String.IsNullOrWhiteSpace(identifier))
      {
        Log.Warning("Rejected lobby lookup with an empty identifier.");
        return null;
      }

      var lobby = this.FindLobby(identifier);
      var room = this.FindUserRoom(identifier);

      if (lobby != null && room != null)
      {
        // A registered lobby must never silently point at a different room,
        // and a room must not be attached to two live lobby instances.
        if (lobby.UserRoom != null && !Object.ReferenceEquals(lobby.UserRoom, room))
        {
          Log.Warning("Rejected lobby lookup for {identifier}: lobby is linked to a different user room.", identifier);
          return null;
        }

        if (room.Lobby != null && !Object.ReferenceEquals(room.Lobby, lobby))
        {
          var registeredRoomLobby = this.FindLobby(room.Lobby.Identifier);
          if (Object.ReferenceEquals(registeredRoomLobby, room.Lobby))
          {
            Log.Warning("Rejected lobby lookup for {identifier}: user room is already linked to another live lobby.", identifier);
            return null;
          }
        }

        lobby.UserRoom = room;
        lobby.RadioURL = room.RadioURL;
        room.Lobby = lobby;
      }
      else if (lobby == null)
      {
        lobby = this.CreateLobby(identifier);
        if (room != null)
        {
          lobby.RadioURL = room.RadioURL;
          lobby.UserRoom = room;
          room.Lobby = lobby;
        }
      }
      else if (lobby.UserRoom != null &&
               !Object.ReferenceEquals(this.FindUserRoom(lobby.UserRoom.Identifier), lobby.UserRoom))
      {
        // Do not leave an orphaned room reference that could grant stale
        // access through Lobby.IsUserRoom.
        lobby.UserRoom = null;
        lobby.RadioURL = null;
      }

      return lobby;
    }

    internal Group FindGroup(int identifier)
    {
      foreach (var player in this.Players)
      {
        if (player.CurrentGroup != null && player.CurrentGroup.Identifier == identifier)
        {
          return player.CurrentGroup;
        }
      }

      return null;
    }

    internal PlayerHandle FindPlayer(string name, uint id = 0)
    {
      PlayerHandle player;
      if (!String.IsNullOrEmpty(name) && this.players.TryGetValue(name, out player))
      {
        return player;
      }

      if (id == 0)
      {
        return null;
      }

      foreach (PlayerHandle candidate in this.players.Values)
      {
        if (candidate != null && candidate.Id == id)
        {
          return candidate;
        }
      }

      return null;
    }

    internal PlayerHandle FindPlayerByUser(User user)
    {
      if (user == null)
      {
        return null;
      }

      foreach (PlayerHandle player in this.players.Values)
      {
        if (player != null && player.User != null && player.User.Id == user.Id)
        {
          return player;
        }
      }

      return null;
    }

    internal PlayerHandle FindPlayerById(uint id)
    {
      foreach (PlayerHandle player in this.players.Values)
      {
        if (player.Id == id)
        {
          return player;
        }
      }

      return null;
    }

    internal Lobby CreateLobby(string identifier)
    {
      Log.Information("Creating lobby {identifier}", identifier);

      var lobby = new Lobby(identifier);
      this.Lobbies.Add(identifier, lobby);
      return lobby;
    }

    internal void RemoveLobby(Lobby lobby)
    {
      if (lobby == null)
      {
        return;
      }

      Lobby current;
      if (this.Lobbies.TryGetValue(lobby.Identifier, out current) &&
          Object.ReferenceEquals(current, lobby))
      {
        Log.Information("Removing lobby {identifier}", lobby.Identifier);

        this.Lobbies.Remove(lobby.Identifier);
        if (lobby.UserRoom != null && Object.ReferenceEquals(lobby.UserRoom.Lobby, lobby))
        {
          lobby.UserRoom.Lobby = null;
        }
      }
      else
      {
        Log.Warning("Couldn't remove lobby {identifier}: the registered instance is missing or has been replaced.", lobby.Identifier);
      }
    }

    internal void AddUserRoom(UserRoom room)
    {
      if (room == null || String.IsNullOrWhiteSpace(room.Identifier))
      {
        Log.Warning("Rejected user room registration with an empty identifier.");
        return;
      }

      UserRoom current;
      if (this.userRooms.TryGetValue(room.Identifier, out current))
      {
        if (Object.ReferenceEquals(current, room))
        {
          return;
        }

        // A caller must explicitly close the existing room before reusing its
        // identifier. Never orphan its lobby or silently replace its owner.
        Log.Warning("Rejected duplicate user room registration {id} from {player_name}; an existing room is still registered.", room.Identifier, room.OwnerName);
        return;
      }

      Log.Information("Adding user room {id}/{name} from {player_name}", room.Identifier, room.Name, room.OwnerName);
      this.userRooms.Add(room.Identifier, room);
    }

    internal void RemoveUserRoom(UserRoom room)
    {
      if (room == null)
      {
        return;
      }

      UserRoom current;
      if (this.userRooms.TryGetValue(room.Identifier, out current) &&
          Object.ReferenceEquals(current, room))
      {
        Log.Information("Removing user room {id}", room.Identifier);
        this.userRooms.Remove(room.Identifier);
      }
      else
      {
        Log.Warning("Ignoring stale user room removal for {id}; the registered instance is missing or has been replaced.", room.Identifier);
      }
    }

    // Identifier-only removal is retained for legacy callers. Lifecycle code
    // should use the identity-aware overload above.
    internal void RemoveUserRoom(string identifier)
    {
      if (this.userRooms.ContainsKey(identifier))
      {
        Log.Information("Removing user room {id}", identifier);
        this.userRooms.Remove(identifier);
      }
      else
      {
        Log.Warning("Couldn't remove user room - {id} doesn't exist", identifier);
      }
    }

    internal UserRoom FindUserRoom(string identifier)
    {
      if (this.userRooms.ContainsKey(identifier))
      {
        return this.userRooms[identifier];
      } else
      {
        return null;
      }
    }

    internal UserRoom FindUserRoom(PlayerHandle handle)
    {
      foreach (var room in this.userRooms.Values)
      {
        if (room.OwnerId == handle.Id)
        {
          return room;
        }
      }

      return null;
    }

    internal bool AddPlayer(PlayerHandle player)
    {
      if (player == null || String.IsNullOrWhiteSpace(player.Name))
      {
        Log.Warning("Rejected player registration with an empty name.");
        return false;
      }

      PlayerHandle current;
      if (this.players.TryGetValue(player.Name, out current))
      {
        if (Object.ReferenceEquals(current, player))
        {
          return true;
        }

        // A second authenticated session must not silently replace the first.
        // An inactive stale entry may be replaced after its logout transition.
        if (current.IsLoginActive())
        {
          Log.Warning("Rejected duplicate active player registration for {name}.", player.Name);
          return false;
        }
      }

      // Character identifiers are unique independently of display names.
      // Reject a second active handle for the same character even if a stale
      // or differently-cased name would otherwise create another dictionary key.
      foreach (var registered in this.players.Values)
      {
        if (registered != null && registered.Id == player.Id &&
            !Object.ReferenceEquals(registered, player) &&
            registered.IsLoginActive())
        {
          Log.Warning("Rejected duplicate active character session for {name} (character id {id}).",
            player.Name, player.Id);
          return false;
        }
      }

      this.players[player.Name] = player;
      return true;
    }

    internal void RemovePlayer(PlayerHandle player)
    {
      if (player == null || String.IsNullOrEmpty(player.Name))
      {
        return;
      }

      PlayerHandle current;
      if (this.players.TryGetValue(player.Name, out current) &&
          Object.ReferenceEquals(current, player))
      {
        this.players.Remove(player.Name);
      }
      else
      {
        // A delayed logout from an older connection must not remove a newer
        // PlayerHandle that has since been registered under the same name.
        Log.Warning("Ignoring stale player removal for {name}; the registered session is missing or has been replaced.", player.Name);
      }
    }
  }
}
