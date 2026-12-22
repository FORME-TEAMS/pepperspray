using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Protocol;
using pepperspray.SharedServices;

namespace pepperspray.ChatServer.Services
{
  internal class RoomRadioService: IDIService
  {
    public void Inject()
    {
    }

    internal bool ShouldDispatch(string text)
    {
      return text.StartsWith("~action2/getRadioID|") || text.StartsWith("~action2/runRadio|");
    }

    internal IPromise<Nothing> Dispatch(PlayerHandle sender, ChatManager manager, IEnumerable<PlayerHandle> recipients, string text)
    {
      var prefix = "~action2/";
      var query = text.Substring(prefix.Length).Split('|');

      Lobby lobby = sender.CurrentLobby;
      if (lobby == null)
      {
        Log.Debug("Player {player} requested radio get/set command when he wasn't in the lobby!", sender.Digest);
        return Nothing.Resolved();
      }

      var lobbyOwnerName = lobby.IsUserRoom ? lobby.UserRoom.OwnerName : lobby.Identifier.Substring(0, lobby.Identifier.Length - "_lobby".Length + 1);
      if (query.First() == "getRadioID")
      {
        var value = lobby.RadioURL ?? "no";

        // Radio URLs may contain private query parameters; never write them to logs.
        Log.Debug("Player {sender} requested radio stream of lobby {identifier}", sender.Digest, lobby.Identifier);
        return sender.Stream.Write(Responses.RunRadio(manager, lobbyOwnerName, value));
      }
      else if (query.First() == "runRadio")
      {
        // A chat command is untrusted input. Require its argument and cap it
        // before storing or broadcasting it; malformed commands must not throw
        // from ElementAt(1) and poison the request promise.
        if (query.Length < 2)
        {
          Log.Warning("Player {sender} sent an incomplete radio update for lobby {identifier}", sender.Digest, lobby.Identifier);
          return Nothing.Resolved();
        }

        var url = query[1].Trim();
        if (url.Length == 0 || url.Length > 2048)
        {
          Log.Warning("Player {sender} sent an invalid radio URL length for lobby {identifier}", sender.Digest, lobby.Identifier);
          return Nothing.Resolved();
        }

        if (lobbyOwnerName == sender.Name || sender.AdminOptions.HasFlag(AdminFlags.RoomManagement))
        {
          // Do not log the URL: deployments may use signed or tokenized stream URLs.
          Log.Debug("Player {sender} updated radio stream for lobby {identifier}", sender.Digest, lobby.Identifier);
          lobby.RadioURL = url;
          if (lobby.IsUserRoom)
          {
            lobby.UserRoom.RadioURL = url;
          }

          if (recipients.Count() > 0)
          {
            return new CombinedPromise<Nothing>(recipients.Select(p => p.Stream.Write(Responses.RunRadio(manager, lobbyOwnerName, url))));
          } else
          {
            return Nothing.Resolved();
          }
        }
        else
        {
          Log.Warning("Player {sender} attempted to run radio stream in lobby {identifier}, which is not his room!", sender.Digest, lobby.Identifier);
          return Nothing.Resolved();
        }
      }
      else
      {
        Debug.Assert(false, "invalid request");
        return Nothing.Resolved();
      }
    }
  }
}
