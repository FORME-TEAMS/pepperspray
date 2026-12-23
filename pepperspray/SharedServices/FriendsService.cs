using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using Newtonsoft.Json;
using pepperspray.LoginServer;
using pepperspray.Utils;

namespace pepperspray.SharedServices
{
  internal class FriendsService: IDIService
  {
    internal class NotFoundException: Exception { }

    private Database db;
    private LoginServerListener loginServer;
    private CharacterService characterService;

    public void Inject()
    {
      this.db = DI.Get<Database>();
      this.loginServer = DI.Get<LoginServerListener>();
      this.characterService = DI.Get<CharacterService>();
    }

  internal void AcceptFriendRequest(string token, uint id, uint friendId)
    {
      Log.Debug("Client character {id} accepting friend request of {friendId}", id, friendId);

      if (id == friendId)
      {
        throw new InvalidOperationException("A character cannot add itself as a friend.");
      }

      string characterName = null;
      string characterSex = null;
      uint recipientId = friendId;
      // Friend links are undirected. Store a canonical pair so a concurrent
      // request from the opposite character produces the same database key.
      var liaison = new FriendLiaison
      {
        InitiatorId = Math.Min(id, friendId),
        ReceiverId = Math.Max(id, friendId)
      };

      try
      {
        // Serialize the database mutation and cache publication with character
        // deletion/login and other relationship updates. Do not retain objects
        // fetched before the transaction: resolve the current cache entries
        // again after the commit while the same lifecycle lock is held.
        this.characterService.ExecuteWithCharacterCacheLock(() =>
        {
          this.characterService.FindAndAuthorize(token, id);
          this.characterService.Find(friendId);

          this.db.Write((c) =>
          {
            var account = c.UserFindByToken(token);
            var storedCharacter = c.CharacterFindById(id);
            var storedFriend = c.CharacterFindById(friendId);
            if (storedCharacter.UserId != account.Id)
            {
              throw new CharacterService.NotAuthorizedException();
            }

            if (c.LiaisonFindByParticipants(storedCharacter, storedFriend).Any())
            {
              throw new InvalidOperationException("These characters are already friends.");
            }

            liaison.InitiatorId = storedCharacter.Id;
            liaison.ReceiverId = storedFriend.Id;
            c.LiaisonInsert(liaison);
            characterName = storedCharacter.Name;
            characterSex = storedCharacter.Sex;
          });

          var character = this.characterService.Find(id);
          var friendCharacter = this.characterService.Find(friendId);
          character.AppendLiaison(liaison);
          friendCharacter.AppendLiaison(liaison);
        });

        try
        {
          this.loginServer.Emit(recipientId, "friend", new Dictionary<string, string>
          {
            { "for", recipientId.ToString() },
            { "id", id.ToString() },
            { "name", characterName },
            { "sex", characterSex },
          });
        }
        catch (LoginServerListener.NotFoundException)
        {
          // The database relationship is valid even when the recipient is
          // offline; they will see it on their next friends-list refresh.
        }
      }
      catch (CharacterService.NotFoundException)
      {
        throw new NotFoundException();
      }
      catch (Database.NotFoundException)
      {
        throw new NotFoundException();
      }
    }

    internal void DeleteFriend(string token, uint id, uint friendId)
    {
      Log.Debug("Client character {id} deleting friend {friendId}", id, friendId);
      uint recipientId = friendId;

      try
      {
        this.characterService.ExecuteWithCharacterCacheLock(() =>
        {
          this.characterService.FindAndAuthorize(token, id);
          this.characterService.Find(friendId);

          this.db.Write((c) =>
          {
            var account = c.UserFindByToken(token);
            var storedCharacter = c.CharacterFindById(id);
            c.CharacterFindById(friendId);
            if (storedCharacter.UserId != account.Id)
            {
              throw new CharacterService.NotAuthorizedException();
            }

            c.LiaisonDeleteByParticipants(storedCharacter.Id, friendId);
          });

          // Resolve the live cached instances only after commit. This avoids
          // mutating detached Character objects captured before a concurrent
          // login, logout or deletion transition.
          var character = this.characterService.Find(id);
          character.RemoveLiaison(friendId);
          var friendCharacter = this.characterService.Find(friendId);
          friendCharacter.RemoveLiaison(id);
        });

        try
        {
          this.loginServer.Emit(recipientId, "unfriend", new Dictionary<string, string>
          {
            { "for", recipientId.ToString() },
            { "id", id.ToString() },
          });
        }
        catch (LoginServerListener.NotFoundException) { }
      }
      catch (Database.NotFoundException)
      {
        throw new NotFoundException();
      }
      catch (CharacterService.NotFoundException)
      {
        throw new NotFoundException();
      }
    }

    internal IEnumerable<uint> GetFriendIDs(Character character)
    {
      IEnumerable<FriendLiaison> liaisons = character.Liaisons;

      if (liaisons == null)
      {
        liaisons = this.db.Read((c) => c.LiaisonFindByCharacter(character));
      }

      return liaisons.Select(a => a.InitiatorId == character.Id ? a.ReceiverId : a.InitiatorId);
    }

    internal string GetFriends(string token, uint id)
    {
      Log.Debug("Client character {id} requesting friends", id);
      try
      {
        Character character = null;
        IEnumerable<FriendLiaison> liaisons = null;

        character = this.characterService.FindAndAuthorize(token, id);
        liaisons = this.db.Read((c) => c.LiaisonFindByCharacter(character));

        var result = new List<Dictionary<string, string>>();
        foreach (var liaison in liaisons)
        {
          Character friend = null;
          try
          {
            friend = this.characterService.Find(liaison.InitiatorId == character.Id ? liaison.ReceiverId : liaison.InitiatorId);
          }
          catch (CharacterService.NotFoundException)
          {
            continue;
          }

          result.Add(new Dictionary<string, string>
          {
            { "id", friend.Id.ToString() },
            { "n", friend.Name },
            { "s", friend.Sex }
          });
        }

        return JsonConvert.SerializeObject(result);
      }
      catch (Database.NotFoundException)
      {
        throw new NotFoundException();
      }
    }
  }
}
