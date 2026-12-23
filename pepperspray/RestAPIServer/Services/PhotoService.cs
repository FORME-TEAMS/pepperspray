using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Serilog;
using pepperspray.SharedServices;
using pepperspray.Utils;

namespace pepperspray.SharedServices
{
  internal class PhotoService: IDIService
  {
    internal class SlotLimitException : Exception { }
    private Database db;
    private CharacterService characterService;

    public void Inject()
    {
      this.db = DI.Get<Database>();
      this.characterService = DI.Get<CharacterService>();
    }

    internal string SetPhoto(string token, uint id, string slot, string hash)
    {
      Log.Debug("Setting photo for character {id}, slot {slot}, to hash {hash}", id, slot, hash);
      string previousHash = null;

      this.characterService.ExecuteWithCharacterCacheLock(() =>
      {
        this.db.Write((c) =>
        {
          var account = c.UserFindByToken(token);
          var character = c.CharacterFindById(id);
          if (character.UserId != account.Id)
          {
            throw new CharacterService.NotAuthorizedException();
          }

          // Revalidate the slot against the current persisted entitlement in
          // the same transaction as the photo-slot insert/update. The REST
          // pre-check is only an early rejection and can become stale when
          // slots are purchased or otherwise changed concurrently.
          uint slotId;
          if (!UInt32.TryParse(slot, out slotId))
          {
            throw new FormatException("Invalid photo slot identifier.");
          }
          if (slotId > character.NumberOfSlots)
          {
            throw new SlotLimitException();
          }

          PhotoSlot photoSlot = null;
          try
          {
            photoSlot = c.PhotoSlotGet(character, slot);
          }
          catch (Database.NotFoundException) { }

          if (photoSlot == null)
          {
            photoSlot = new PhotoSlot
            {
              CharacterId = character.Id,
              Identifier = slot,
              Hash = hash,
            };
            c.PhotoSlotInsert(photoSlot);
          }
          else
          {
            previousHash = photoSlot.Hash;
            photoSlot.Hash = hash;
            c.PhotoSlotUpdate(photoSlot);
          }
        });
      });

      return previousHash;
    }

    internal bool DeletePhoto(string token, Character character, PhotoSlot slot)
    {
      bool hashStillReferenced = false;
      this.characterService.ExecuteWithCharacterCacheLock(() =>
      {
        this.db.Write((c) =>
        {
          var account = c.UserFindByToken(token);
          var storedCharacter = c.CharacterFindById(character.Id);
          var storedSlot = c.PhotoSlotFind(character.Id, slot.Identifier);
          if (storedCharacter.UserId != account.Id ||
              storedCharacter.UserId != character.UserId ||
              storedSlot.Id != slot.Id ||
              !String.Equals(storedSlot.Hash, slot.Hash, StringComparison.Ordinal))
          {
            throw new Database.NotFoundException();
          }

          if (storedCharacter.AvatarSlot == storedSlot.Identifier)
          {
            storedCharacter.AvatarSlot = null;
            c.CharacterUpdate(storedCharacter);
          }

          c.PhotoSlotDelete(storedSlot);
          hashStillReferenced = c.PhotoSlotHashIsReferenced(storedSlot.Hash);
        });

        if (character.AvatarSlot == slot.Identifier)
        {
          character.AvatarSlot = null;
        }
      });

      return hashStillReferenced;
    }

    internal bool IsPhotoHashReferenced(string hash)
    {
      return this.db.Read((c) => c.PhotoSlotHashIsReferenced(hash));
    }

    internal PhotoSlot GetPhoto(uint id, string slot)
    {
        return this.db.Read((c) => c.PhotoSlotFind(id, slot));
    }

    internal void SetAvatar(string token, uint id, string slot)
    {
      this.characterService.ExecuteWithCharacterCacheLock(() =>
      {
        this.db.Write((c) =>
        {
          var account = c.UserFindByToken(token);
          var storedCharacter = c.CharacterFindById(id);
          if (storedCharacter.UserId != account.Id)
          {
            throw new CharacterService.NotAuthorizedException();
          }

          // Do not persist an avatar pointer to a missing photo slot.
          c.PhotoSlotFind(id, slot);
          storedCharacter.AvatarSlot = slot;
          c.CharacterUpdate(storedCharacter);
        });

        var character = this.characterService.Find(id);
        character.AvatarSlot = slot;
      });
    }
  }
}
