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
using pepperspray.Utils;
using pepperspray.Resources;

namespace pepperspray.SharedServices
{
  internal class OfflineMessageService: IDIService
  {
    private Database db;
    private CharacterService characterService;
    private LoginService loginService;

    public void Inject()
    {
      this.db = DI.Get<Database>();
      this.characterService = DI.Get<CharacterService>();
      this.loginService = DI.Get<LoginService>();
    }

    internal IPromise<Nothing> QueueMessage(PlayerHandle sender, string recipientName, string messageText)
    {
      try
      {
        Log.Debug("Offline message queue: from {sender} to {recipientName}", sender.Digest, recipientName);
        Character recipient = null;

        // Serialize recipient resolution and queue insertion with character
        // deletion. Otherwise a recipient can be deleted after Find returns
        // but before the offline-message row is committed.
        this.characterService.ExecuteWithCharacterCacheLock(() =>
        {
          recipient = this.characterService.Find(recipientName);
          var dateString = DateTime.Now.ToShortDateString();
          var timeString = DateTime.Now.ToShortTimeString();

          var message = new OfflineMessage
          {
            SenderId = sender.Id,
            RecepientId = recipient.Id,
            Message = String.Format("{0} {1}: {2}", dateString, timeString, messageText),
          };

          this.db.Write((c) => c.OfflineMessageInsert(message));
        });

        return sender.Stream.Write(Responses.ServerPrivateChatMessage(
          recipient.Name,
          recipient.Id,
          Strings.PLAYER_IS_OFFLINE_MESSAGES_WILL_BE_DELIVERED
          ));
      }
      catch (CharacterService.NotFoundException)
      {
        Log.Warning("Failed to queue offline message from {sender} - {recipientName} not found!", sender.Digest, recipientName);
        return Nothing.Resolved();
      }
      catch (Database.NotFoundException)
      {
        Log.Warning("Failed to queue offline message from {sender} - {recipientName} not found!", sender.Digest, recipientName);
        return Nothing.Resolved();
      }
    }

    internal IEnumerable<OfflineMessageDelivery> PopMessages(string token, uint recipientId)
    {
      List<OfflineMessageDelivery> messages = new List<OfflineMessageDelivery>();

      // Serialize authorization and queue consumption with character deletion.
      // Revalidate the account and ownership inside the same transaction as
      // the destructive read so a stale pre-transaction authorization cannot
      // consume messages for a deleted or no-longer-owned character.
      this.characterService.ExecuteWithCharacterCacheLock(() =>
      {
        this.characterService.FindAndAuthorize(token, recipientId);

        this.db.Write((c) =>
        {
          var account = c.UserFindByToken(token);
          var character = c.CharacterFindById(recipientId);
          if (character.UserId != account.Id)
          {
            throw new CharacterService.NotAuthorizedException();
          }

          // Fetch and remove the queue in one transaction so concurrent polls
          // cannot both receive the same offline messages.
          messages = c.OfflineMessageFindForDelivery(character.Id).ToList();
          c.OfflineMessageDelete(character.Id);
        });
      });

      return messages;
    }

    internal Dictionary<uint, bool> CheckMessages(string token)
    {
      var result = new Dictionary<uint, bool>();

      // Keep the account/character snapshot and all queue checks consistent
      // with queue insertion, consumption and character deletion. Locking the
      // Database object itself does not coordinate with Database.Read/Write.
      this.characterService.ExecuteWithCharacterCacheLock(() =>
      {
        var user = this.loginService.AuthorizeUser(token);
        var characters = this.db.Read((c) => c.CharactersFindByUser(user).ToList());
        var recipientsWithMessages = this.db.Read((c) =>
          c.OfflineMessageFindRecipients(characters.Select(character => character.Id)));

        foreach (var character in characters)
        {
          result[character.Id] = recipientsWithMessages.Contains(character.Id);
        }
      });

      return result;
    }
  }
}
