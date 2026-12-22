using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.SharedServices;
using pepperspray.ChatServer.Services;

namespace pepperspray.ChatServer.Protocol.Requests
{
  internal class LobbyJoin: ARequest
  {
    private string lobbyIdentifier;
    private Lobby lobby;
    private LobbyService lobbyService = DI.Get<LobbyService>();

    internal static LobbyJoin Parse(Message ev)
    {
      if (ev == null || ev.data == null)
      {
        return null;
      }

      var identifier = ev.data.ToString();
      if (String.IsNullOrWhiteSpace(identifier))
      {
        return null;
      }

      return new LobbyJoin
      {
        lobbyIdentifier = identifier
      };
    }

    internal override bool Validate(PlayerHandle sender, ChatManager server)
    {
      if (!base.Validate(sender, server))
      {
        return false;
      }

      lock(server)
      {
        this.lobby = server.World.FindOrCreateLobby(this.lobbyIdentifier);
      }

      // World can reject a conflicting/stale room-to-lobby association.
      // Fail closed rather than passing a null lobby into access checks.
      return this.lobby != null && lobbyService.PlayerCanJoinLobby(sender, this.lobby);
    }

    internal override IPromise<Nothing> Process(PlayerHandle sender, ChatManager server)
    {
      return this.lobbyService.Join(sender, this.lobby);
    }
  }
}
