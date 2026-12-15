using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using RSG;
using Serilog;
using pepperspray.CIO;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Protocol;
using pepperspray.Utils;
using pepperspray.SharedServices;
using pepperspray.ChatServer.Services.Events;

namespace pepperspray.ChatServer.Services
{
  internal class GroupService: IDIService, PlayerLoggedInEvent.IListener, PlayerLoggedOffEvent.IListener
  {
    private ChatManager server;
    private Random random;

    public void Inject()
    {
      this.server = DI.Get<ChatManager>();
      this.random = new Random();
    }

    public void PlayerLoggedIn(PlayerLoggedInEvent ev)
    {
      this.ResetGroup(ev.Handle);
      this.JoinGroup(ev.Handle, ev.Handle.CurrentGroup, true);
    }

    public void PlayerLoggedOff(PlayerLoggedOffEvent ev)
    {
      if (ev.Handle.CurrentGroup != null)
      {
        this.LeaveGroup(ev.Handle);
      }
    }

    internal IPromise<Nothing> JoinGroup(PlayerHandle player, Group group, bool onLogin = false)
    {
      if (group == null)
      {
        return Nothing.Resolved();
      }

      List<IPromise<Nothing>> promises = new List<IPromise<Nothing>>();
      lock (this.server)
      {
        // A login first creates a private group and then joins that same
        // group. Do not leave/re-enter it or send the player a duplicate add.
        if (player.CurrentGroup != null && !Object.ReferenceEquals(player.CurrentGroup, group))
        {
          promises.Add(this.LeaveGroup(player));
        }

        var otherPlayers = group.Players.Where(a => !a.Equals(player)).ToArray();
        promises.AddRange(otherPlayers.Select(a => a.Stream.Write(Responses.GroupAdd(player))));
        player.CurrentGroup = group;
        if (!group.ContainsPlayer(player))
        {
          group.AddPlayer(player);
        }
      }

      promises.Add(player.Stream.Write(Responses.MyGroup(group)));
      if (onLogin == false)
      {
        promises.Add(player.Stream.Write(Responses.GroupList(group.Players)));
      }
      return new CombinedPromise<Nothing>(promises);
    }

    internal IPromise<Nothing> LeaveGroup(PlayerHandle player)
    {
      List<IPromise<Nothing>> promises = new List<IPromise<Nothing>>();
      lock (this.server)
      {
        var group = player.CurrentGroup;
        this.ResetGroup(player);
        promises.Add(player.Stream.Write(Responses.MyGroup(player.CurrentGroup)));

        if (group != null)
        {
          group.RemovePlayer(player);
          promises.AddRange(group.Players.Select(a => a.Stream.Write(Responses.GroupLeave(player))));
        }
      }

      return new CombinedPromise<Nothing>(promises);
    }

    internal void ResetGroup(PlayerHandle sender)
    {
      // Keep identifier allocation and publication of the new group atomic.
      // Otherwise two simultaneous logins can both observe an unused ID.
      lock (this.server)
      {
        var group = new Group(this.NextGroupIdentifier());
        group.AddPlayer(sender);

        sender.CurrentGroup = group;
      }
    }

    internal int NextGroupIdentifier()
    {
      // Random is not thread-safe, and an identifier collision would merge
      // otherwise unrelated players when World.FindGroup resolves the ID.
      lock (this.server)
      {
        int identifier;
        do
        {
          identifier = this.random.Next();
        }
        while (this.server.World.FindGroup(identifier) != null);

        return identifier;
      }
    }
  }
}
