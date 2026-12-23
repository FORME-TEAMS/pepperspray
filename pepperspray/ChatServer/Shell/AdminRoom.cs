using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using RSG;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Services;
using pepperspray.ChatServer.Protocol;
using pepperspray.Utils;
using pepperspray.SharedServices;
using pepperspray.Resources;

namespace pepperspray.ChatServer.Shell
{
  internal class AdminRoom: AShellCommand
  {
    private UserRoomService userRoomService = DI.Get<UserRoomService>();
    private ShellDispatcher dispatcher = DI.Get<ShellDispatcher>();
    private ChatManager manager = DI.Get<ChatManager>();

    internal override bool HasPermissionToExecute(PlayerHandle sender)
    {
      return sender.AdminOptions.HasFlag(AdminFlags.RoomManagement);
    }

    internal override bool WouldDispatch(string tag, IEnumerable<string> arguments)
    {
      return tag.Equals("/aroom");
    }

    internal override IPromise<Nothing> Dispatch(PlayerHandle sender, CommandDomain domain, string tag, IEnumerable<string> arguments)
    {
      if (arguments.Count() < 1 ||
          ((arguments.ElementAt(0) == "priority" || arguments.ElementAt(0) == "close") && arguments.Count() < 2))
      {
        return this.dispatcher.InvalidUsage(domain);
      }

      var command = arguments.ElementAt(0);
      if (command.Equals("priority"))
      {
        if (!AdminCommandParsing.TryParseRoomIdentifier(arguments.ElementAt(1), out var id))
        {
          return this.dispatcher.InvalidUsage(domain);
        }

        bool prioritized;
        string error;
        if (!this.manager.ToggleManagementRoomPriority(id, out prioritized, out error))
        {
          return error == "room_not_found"
            ? this.dispatcher.Error(domain, Strings.ROOM_HAS_NOT_BEEN_FOUND, id)
            : this.dispatcher.InvalidUsage(domain);
        }

        return this.dispatcher.Output(domain, prioritized ? Strings.ROOM_NOW_PRIORITIZED : Strings.ROOM_NOW_NOT_PRIORITIZED);
      }
      else if (command.Equals("close"))
      {
        if (!AdminCommandParsing.TryParseRoomIdentifier(arguments.ElementAt(1), out var id))
        {
          return this.dispatcher.InvalidUsage(domain);
        }

        if (!this.userRoomService.TryCloseAdminRoom(id, out var error, out var closePromise))
        {
          return error == "room_not_found"
            ? this.dispatcher.Error(domain, Strings.ROOM_HAS_NOT_BEEN_FOUND, id)
            : this.dispatcher.InvalidUsage(domain);
        }

        return closePromise.Then(a => this.dispatcher.Output(domain, Strings.ROOM_CLOSED));
      }
      else
      {
        return this.dispatcher.Error(domain, Strings.UNKNOWN_COMMAND, command);
      }
    }
  }
}
