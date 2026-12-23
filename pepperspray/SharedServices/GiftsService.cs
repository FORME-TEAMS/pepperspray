using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using pepperspray.ChatServer.Game;
using pepperspray.ChatServer.Services.Events;
using pepperspray.LoginServer;
using pepperspray.Resources;

namespace pepperspray.SharedServices
{
  internal class GiftsService: IDIService, PlayerLoggedOffEvent.IListener
  {
    internal class NotFoundException : Exception { }
    internal class NotEnoughCurrencyException : Exception { }
    internal class SlotsAmountExceeded : Exception { }

    private Configuration config;
    private LoginServerListener loginServer;
    private CharacterService characterService;
    private Database db;

    private uint PageCount = 10;

    public void Inject()
    {
      this.config = DI.Get<Configuration>();
      this.loginServer = DI.Get<LoginServerListener>();
      this.characterService = DI.Get<CharacterService>();
      this.db = DI.Get<Database>();
    }

    internal List<Dictionary<string, object>> GetGifts(uint id, uint offset)
    {
      var result = new List<Dictionary<string, object>>();
      IEnumerable<Gift> gifts = this.db.Read((c) => c.GiftsFind(id, offset, this.PageCount));

      foreach (var gift in gifts)
      {
        Character sender = null;
        try
        {
          sender = this.characterService.Find(gift.SenderId);
        }
        catch (CharacterService.NotFoundException)
        {
          continue;
        }

        result.Add(new Dictionary<string, object>
        {
          { "id", String.Format("{0}{1}", this.giftIdPrefix(), gift.Id) },
          { "from", new Dictionary<string, object>
            {
              { "id", sender.Id },
              { "name", sender.Name },
              { "sex", sender.Sex }
            }
          },
          { "pic", gift.Identifier },
          { "date", gift.Date },
          { "message", gift.Message },
        });
      }

      return result;
    }

    internal void SendGift(string token, uint senderId, uint recipientId, string giftIdentifier, string message)
    {
      Log.Debug("Character {sender} sending gift to {recipient}: {gift_identifier}", senderId, recipientId, giftIdentifier);

      try
      {
        var character = this.characterService.FindAndAuthorize(token, senderId);

        var gift = new Gift
        {
          SenderId = senderId,
          RecepientId = recipientId,
          Identifier = giftIdentifier,
          Message = message,
          Date = DateTime.Now
        };

        // Revalidate both character records and the token owner inside the
        // same transaction as the charge and gift insert. The earlier cached
        // authorization alone is not sufficient if a character was deleted
        // between authorization and persistence.
        this.db.Write((c) =>
        {
          var authenticatedUser = c.UserFindByToken(token);
          var storedSender = c.CharacterFindById(senderId);
          c.CharacterFindById(recipientId);

          if (storedSender.UserId != authenticatedUser.Id ||
              storedSender.UserId != character.UserId)
          {
            throw new NotFoundException();
          }

          if (this.config.Currency.Enabled)
          {
            if (authenticatedUser.Currency < 300)
            {
              throw new NotEnoughCurrencyException();
            }

            authenticatedUser.Currency -= 300;
            c.UserUpdate(authenticatedUser);
          }

          c.GiftInsert(gift);
        });

        try
        {
          this.loginServer.Emit(recipientId, "gift", new Dictionary<string, string>
          {
            { "for", recipientId.ToString() },
          });
        } catch (LoginServerListener.NotFoundException) {
          Log.Debug("GiftsService failed to send gift notification to {recipient} - login server connection not found", recipientId);
        }
      }
      catch (Database.NotFoundException)
      {
        Log.Warning("Gift send failed for character {sender}: account or character not found", senderId);
        throw new NotFoundException();
      }
    }

    internal void DeleteGift(string token, uint characterId, string giftIdentifier)
    {
      Log.Debug("Character {characterId} deleting gift {gift_identifier}", characterId, giftIdentifier);

      try
      {
        var prefix = this.giftIdPrefix();
        if (String.IsNullOrWhiteSpace(giftIdentifier)
            || !giftIdentifier.StartsWith(prefix, StringComparison.Ordinal))
        {
          throw new NotFoundException();
        }

        var giftId = Convert.ToUInt32(giftIdentifier.Substring(prefix.Length));
        this.db.Write((c) =>
        {
          // Resolve the session owner, character and gift again in the same
          // transaction as deletion. A gift read before the write transaction
          // could otherwise be deleted after ownership or recipient state changed.
          var account = c.UserFindByToken(token);
          var character = c.CharacterFindById(characterId);
          var gift = c.GiftFindById(giftId);

          if (character.UserId != account.Id)
          {
            throw new CharacterService.NotAuthorizedException();
          }

          if (gift.RecepientId != character.Id)
          {
            throw new NotFoundException();
          }

          c.GiftDelete(gift);
        });
      }
      catch (Database.NotFoundException)
      {
        Log.Warning("Gift deletion failed for character {characterId}: gift {id} or account not found", characterId, giftIdentifier);
        throw new NotFoundException();
      }
    }

    internal void BuySlot(string token, uint fromId, uint toId)
    {
      Log.Debug("Character {sender} buying a photo slot for {recipient}", fromId, toId);

      try
      {
        var senderCharacter = this.characterService.FindAndAuthorize(token, fromId);
        var slotsExceeded = false;
        var notEnoughCurrency = false;
        uint price = 0;
        uint currentCurrency = 0;

        // Read the current balance and slot count inside the same serialized
        // transaction as the updates. Two simultaneous purchases can no longer
        // spend the same balance or overwrite each other's slot increment.
        this.db.Write((c) =>
        {
          var senderUser = c.UserFindByToken(token);
          var storedSender = c.CharacterFindById(fromId);
          var recipientCharacter = c.CharacterFindById(toId);

          if (storedSender.UserId != senderUser.Id ||
              storedSender.UserId != senderCharacter.UserId)
          {
            throw new NotFoundException();
          }

          if (recipientCharacter.NumberOfSlots >= this.config.PlayerMaxPhotoSlots)
          {
            slotsExceeded = true;
            return;
          }

          price = this.nextSlotPrice(recipientCharacter.NumberOfSlots);
          currentCurrency = senderUser.Currency;
          if (senderUser.Currency < price)
          {
            notEnoughCurrency = true;
            return;
          }

          senderUser.Currency -= price;
          recipientCharacter.NumberOfSlots += 1;

          c.UserUpdate(senderUser);
          c.CharacterUpdate(recipientCharacter);
        });

        if (slotsExceeded)
        {
          try
          {
            this.loginServer.Emit(token, "alert", String.Format(Strings.PHOTO_SLOTS_NUMBER_EXCEEDED, this.config.PlayerMaxPhotoSlots));
          }
          catch (LoginServerListener.NotFoundException)
          {
            Log.Warning("Failed to notify character {sender} about rejected photo-slot purchase - login server session not found", fromId);
          }

          throw new SlotsAmountExceeded();
        }

        if (notEnoughCurrency)
        {
          try
          {
            this.loginServer.Emit(token, "alert", String.Format(Strings.NOT_ENOUGH_COINS_REQUIRED, price, currentCurrency));
          }
          catch (LoginServerListener.NotFoundException)
          {
            Log.Warning("Failed to notify character {sender} about rejected photo-slot purchase - login server session not found", fromId);
          }

          throw new NotEnoughCurrencyException();
        }
      }
      catch (Database.NotFoundException)
      {
        Log.Warning("Photo-slot purchase failed for character {sender}: account or character not found", fromId);
        throw new NotFoundException();
      }
    }

    internal void ChangeCurrency(User user_, int amount)
    {
      Log.Information("Changing currency amount of user {username} by {amount}", user_.Username, amount);

      // Re-read and calculate the balance under the same write transaction.
      // This avoids stale updates overwriting a concurrent purchase or gift.
      this.db.Write((c) =>
      {
        var user = c.UserFind(user_.Id);
        var nextBalance = (long)user.Currency + amount;

        if (nextBalance < 0)
        {
          throw new NotEnoughCurrencyException();
        }

        if (nextBalance > UInt32.MaxValue)
        {
          throw new OverflowException("Currency balance cannot exceed UInt32.MaxValue.");
        }

        user.Currency = (uint)nextBalance;
        c.UserUpdate(user);
      });
    }

    internal void TransferCurrency(User sender_, User recipient_, uint amount)
    {
      if (sender_.Id.Equals(recipient_.Id))
      {
        throw new ArgumentException();
      }

      // Both balances are loaded and updated inside one transaction so a
      // concurrent transfer cannot spend the same funds twice.
      this.db.Write((c) =>
      {
        var sender = c.UserFind(sender_.Id);
        var recipient = c.UserFind(recipient_.Id);

        Log.Information("User {sender} transferring currency to {recipient} in amount of {amount}", sender.Username, recipient.Username, amount);

        if (sender.Currency < amount)
        {
          throw new NotEnoughCurrencyException();
        }

        if (UInt32.MaxValue - recipient.Currency < amount)
        {
          throw new OverflowException("Recipient currency balance would overflow UInt32.");
        }

        sender.Currency -= amount;
        recipient.Currency += amount;

        c.UserUpdate(sender);
        c.UserUpdate(recipient);
      });
    }

    internal uint GetCurrency(User user_)
    {
      return this.db.Read((c) => c.UserFind(user_.Username)).Currency;
    }

    internal uint GetCurrency(uint id)
    {
      return this.db.Read((c) => c.UserFind(id)).Currency;
    }

    internal uint GrantOnlineBonus(User user_, TimeSpan timeSpan)
    {
      if (this.config.Currency.Enabled && this.config.Currency.BonusPerHourOnline != 0)
      {
        uint delta = 0;

        this.db.Write((c) =>
        {
          var user = c.UserFind(user_.Id);
          var calculatedBonus = Math.Floor(Math.Max(0, timeSpan.TotalHours) * this.config.Currency.BonusPerHourOnline);
          delta = calculatedBonus >= UInt32.MaxValue ? UInt32.MaxValue : (uint)calculatedBonus;

          if (this.config.Currency.SoftCap != -1)
          {
            if (this.config.Currency.SoftCap < 0)
            {
              throw new InvalidOperationException("Currency soft cap must be -1 or a non-negative value.");
            }

            var softCap = (uint)this.config.Currency.SoftCap;
            if (user.Currency >= softCap)
            {
              delta = 0;
            }
            else
            {
              delta = Math.Min(delta, softCap - user.Currency);
            }
          }

          // Protect the unsigned balance from overflow even when no soft cap
          // is configured.
          delta = Math.Min(delta, UInt32.MaxValue - user.Currency);
          user.Currency += delta;
          c.UserUpdate(user);
        });

        Log.Information("Granting online currency bonus of {delta} for {user}, has been online for {timeSpan}", delta, user_.Username, timeSpan);
        return delta;
      }
      else
      {
        throw new InvalidOperationException();
      }
    }

    public void PlayerLoggedOff(PlayerLoggedOffEvent ev)
    {
      if (this.config.Currency.Enabled)
      {
        try
        {
          this.GrantOnlineBonus(ev.Handle.User, DateTime.Now -ev.Handle.LoggedAt);
        } catch (Database.NotFoundException)
        {
          Log.Warning("Failed to grant bonus - user {username} not found in the db!", ev.Handle.User.Username);
        }
      }
    }

    private string giftIdPrefix()
    {
      return "gift_";
    }

    private uint nextSlotPrice(uint number)
    {
      return (uint)(150 * Math.Pow(2, number - 1));
    }
  }
}
