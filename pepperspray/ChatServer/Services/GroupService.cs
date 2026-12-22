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
      if (ev == null || ev.Handle == null || !ev.Handle.IsLoginActive())
      {
        return;
      }

      this.ResetGroup(ev.Handle);
      this.server.Sink(this.JoinGroup(ev.Handle, ev.Handle.CurrentGroup, true));
    }

    public void PlayerLoggedOff(PlayerLoggedOffEvent ev)
    {
      if (ev == null || ev.Handle == null)
      {
        return;
      }

      // LeaveGroup rechecks CurrentGroup under the world lock. Invoke it even
      // when the initial state appears empty so a concurrent stale join cannot
      // leave an offline handle attached to a group.
      this.server.Sink(this.LeaveGroup(ev.Handle, true));
    }

    internal IPromise<Nothing> JoinGroup(PlayerHandle player, Group group, bool onLogin = false)
    {
      if (group == null)
      {
        return Nothing.Resolved();
      }

      PlayerHandle[] previousGroupPlayers = new PlayerHandle[] { };
      PlayerHandle[] otherPlayers;
      PlayerHandle[] groupPlayersSnapshot;
      bool alreadyMember = false;

      lock (this.server)
      {
        // A request validated before logout must not reattach an inactive
        // PlayerHandle after the logout event has detached it.
        if (!player.IsLoginActive())
        {
          return Nothing.Resolved();
        }

        // Validation and processing are separate phases. The target group may
        // have disappeared or its identifier may now resolve to another group.
        // During login, PlayerLoggedIn is dispatched immediately before the
        // player is published in World.Players. Validate the freshly created
        // private group by its owner reference instead of the world lookup.
        bool isCurrentLoginGroup = onLogin &&
          Object.ReferenceEquals(player.CurrentGroup, group) &&
          group.ContainsPlayer(player);
        if (!isCurrentLoginGroup &&
            !Object.ReferenceEquals(this.server.World.FindGroup(group.Identifier), group))
        {
          Log.Warning("Rejected stale group join for {player} to group {group}.", player.Digest, group.Identifier);
          return Nothing.Resolved();
        }

        var previousGroup = player.CurrentGroup;
        if (Object.ReferenceEquals(previousGroup, group) && group.ContainsPlayer(player))
        {
          alreadyMember = true;
          otherPlayers = new PlayerHandle[] { };
          groupPlayersSnapshot = group.Players.ToArray();
        }
        else
        {
          if (previousGroup != null && !Object.ReferenceEquals(previousGroup, group))
          {
            previousGroup.RemovePlayer(player);
            previousGroupPlayers = previousGroup.Players.ToArray();
          }

          // Normalize membership before snapshotting recipients.
          group.RemovePlayer(player);
          otherPlayers = group.Players.ToArray();
          group.AddPlayer(player);
          player.CurrentGroup = group;
          groupPlayersSnapshot = group.Players.ToArray();
        }
      }

      var promises = new List<IPromise<Nothing>>();
      promises.AddRange(previousGroupPlayers.Select(a => a.Stream.Write(Responses.GroupLeave(player))));
      if (!alreadyMember)
      {
        promises.AddRange(otherPlayers.Select(a => a.Stream.Write(Responses.GroupAdd(player))));
      }

      // Login still needs the authoritative MyGroup response even though
      // ResetGroup has already placed the player in this private group.
      promises.Add(player.Stream.Write(Responses.MyGroup(group)));
      if (onLogin == false)
      {
        promises.Add(player.Stream.Write(Responses.GroupList(groupPlayersSnapshot)));
      }

      return new CombinedPromise<Nothing>(promises);
    }

    internal IPromise<Nothing> LeaveGroup(PlayerHandle player, bool onLogout = false)
    {
      PlayerHandle[] remainingPlayers;
      Group privateGroup = null;

      lock (this.server)
      {
        // Ignore a leave request that was validated before the player logged
        // off; only the explicit logout path may mutate inactive membership.
        if (!onLogout && !player.IsLoginActive())
        {
          return Nothing.Resolved();
        }

        var previousGroup = player.CurrentGroup;
        if (previousGroup != null)
        {
          previousGroup.RemovePlayer(player);
          remainingPlayers = previousGroup.Players.ToArray();
        }
        else
        {
          remainingPlayers = new PlayerHandle[] { };
        }

        if (onLogout)
        {
          player.CurrentGroup = null;
        }
        else
        {
          // Preserve the normal leave contract: create a fresh private group.
          privateGroup = new Group(this.NextGroupIdentifier());
          privateGroup.AddPlayer(player);
          player.CurrentGroup = privateGroup;
        }
      }

      var promises = new List<IPromise<Nothing>>();
      if (privateGroup != null)
      {
        promises.Add(player.Stream.Write(Responses.MyGroup(privateGroup)));
      }
      promises.AddRange(remainingPlayers.Select(a => a.Stream.Write(Responses.GroupLeave(player))));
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
