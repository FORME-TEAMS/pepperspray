using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace pepperspray.ChatServer.Game
{
  internal class Group
  {
    internal int Identifier;
    internal List<PlayerHandle> Players;

    internal Group(int identifier)
    {
      this.Identifier = identifier;
      this.Players = new List<PlayerHandle>();
    }

    internal void AddPlayer(PlayerHandle player)
    {
      if (player == null)
      {
        return;
      }

      // PlayerHandle equality represents the character identity. Remove every
      // previous entry for that identity before publishing the current handle.
      this.Players.RemoveAll(existing => Object.Equals(existing, player));
      this.Players.Add(player);
    }

    internal void RemovePlayer(PlayerHandle player)
    {
      if (player == null)
      {
        return;
      }

      // Remove all legacy duplicates, not just the first matching entry.
      this.Players.RemoveAll(existing => Object.Equals(existing, player));
    }

    internal bool ContainsPlayer(PlayerHandle player)
    {
      return player != null && this.Players.Exists(existing => Object.Equals(existing, player));
    }
  }
}
