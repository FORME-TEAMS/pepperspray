using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using RSG;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Protocol;
using pepperspray.SharedServices;
using pepperspray.Resources;

namespace pepperspray.ChatServer.Shell
{
  internal class AdminMoney : AShellCommand
  {
    private Configuration config = DI.Get<Configuration>();
    private GiftsService giftService = DI.Get<GiftsService>();
    private ShellDispatcher dispatcher = DI.Get<ShellDispatcher>();
    private ChatManager manager = DI.Get<ChatManager>();

    internal override bool HasPermissionToExecute(PlayerHandle sender)
    {
      return sender.AdminOptions.HasFlag(AdminFlags.Currency);
    }

    internal override bool WouldDispatch(string tag, IEnumerable<string> arguments)
    {
      return tag.Equals("/amoney");
    }

    internal override IPromise<Nothing> Dispatch(PlayerHandle sender, CommandDomain domain, string tag, IEnumerable<string> arguments)
    {
      try
      {
        var playerName = arguments.ElementAt(0).Trim();
        if (!AdminCommandParsing.TryParseInt32(arguments.ElementAt(1).Trim(), out var amount))
        {
          return this.dispatcher.InvalidUsage(domain);
        }

        PlayerHandle[] players;

        lock (this.manager)
        {
          if (playerName.Equals("\\world"))
          {
            players = this.manager.World.Players.ToArray();
          }
          else if (playerName.Equals("\\lobby"))
          {
            if (sender.CurrentLobby == null)
            {
              return this.dispatcher.Error(domain, Strings.YOU_ARE_NOT_IN_LOBBY);
            }

            players = sender.CurrentLobby.Players.ToArray();
          }
          else
          {
            var player = CommandUtils.GetPlayer(playerName, domain, this.manager);
            if (player == null)
            {
              return this.dispatcher.Error(domain, Strings.PLAYER_NOT_FOUND, playerName);
            }

            players = new PlayerHandle[] { player };
          }
        }

        if (this.config.Currency.Enabled == false)
        {
          return this.dispatcher.Error(domain, Strings.CURRENCY_IS_NOT_ENABLED);
        }

        var creditedPlayers = new List<PlayerHandle>();
        var failedCount = 0;
        foreach (var player in players)
        {
          try
          {
            this.giftService.ChangeCurrency(player.User, amount);
            creditedPlayers.Add(player);
          }
          catch (GiftsService.NotEnoughCurrencyException)
          {
            failedCount++;
            Log.Warning("Failed to adjust currency for player {player}: insufficient balance for requested amount {amount}", player.Digest, amount);
          }
        }

        if (creditedPlayers.Count == 0)
        {
          return this.dispatcher.Error(domain, "Currency adjustment was not applied to any selected player.");
        }

        var message = String.Format(Strings.YOU_HAVE_BEEN_GIFTED_COINS_FROM_ADMIN, amount);
        return new CombinedPromise<Nothing>(creditedPlayers.Select(p => p.Stream.Write(Responses.ServerDirectMessage(this.manager, message))))
          .Then(a => failedCount == 0
            ? this.dispatcher.Output(domain, Strings.DONE)
            : this.dispatcher.Error(domain, "Currency adjustment partially failed for {0} selected player(s).", failedCount));
      }
      catch (Exception e)
      {
        if (e is FormatException || e is ArgumentOutOfRangeException)
        {
          return this.dispatcher.InvalidUsage(domain);
        }
        else
        {
          throw;
        }
      }

    }
  }
}
