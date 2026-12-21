using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Services;
using pepperspray.Utils;
using pepperspray.SharedServices;

namespace pepperspray.ChatServer.Protocol.Requests
{
  internal class RoomClose: ARequest
  {
    private string identifier;
    private UserRoom userRoom;

    private UserRoomService userRoomService = DI.Get<UserRoomService>();

    internal static RoomClose Parse(Message ev)
    {
      if (ev == null || ev.data == null)
      {
        return null;
      }

      var roomIdentifier = ev.data.ToString();
      if (String.IsNullOrWhiteSpace(roomIdentifier))
      {
        return null;
      }

      return new RoomClose
      {
        identifier = roomIdentifier
      };
    }

    internal override bool Validate(PlayerHandle sender, ChatManager server)
    {
      if (!base.Validate(sender, server))
      {
        return false;
      }

      lock (server)
      {
        this.userRoom = server.World.FindUserRoom(this.identifier);
      }

      // Room identifiers are client-controlled. Authorize by the stored owner
      // ID rather than a name-prefix comparison (e.g. "Ann" vs "Anna").
      return this.userRoom != null
        && (this.userRoom.OwnerId == sender.Id
          || sender.AdminOptions.HasFlag(AdminFlags.RoomManagement));
    }

    internal override IPromise<Nothing> Process(PlayerHandle sender, ChatManager server)
    {
      return this.userRoomService.CloseRoom(this.userRoom);
    }
  }
}
