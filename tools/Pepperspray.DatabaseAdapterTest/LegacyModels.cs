using System;

namespace pepperspray.SharedServices
{
    public class Character
    {
        public uint Id { get; set; }
        public uint UserId { get; set; }
        public uint SpouseId { get; set; }
        public string AvatarSlot { get; set; } = null!;
        public uint NumberOfSlots { get; set; }
        public DateTime LastLogin { get; set; }
        public string Name { get; set; } = null!;
        public string Sex { get; set; } = null!;
        public string Appearance { get; set; } = null!;
        public string ProfileJSON { get; set; } = null!;
    }

    internal class User
    {
        public uint Id { get; set; }
        public int AdminFlags { get; set; }
        public uint Currency { get; set; }
        public string Username { get; set; } = null!;
        public string PasswordHash { get; set; } = null!;
        public string Token { get; set; } = null!;
        public string Status { get; set; } = null!;
        public DateTime LastSeenAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public double TotalSecondsOnline { get; set; }
        public string LastEndpoints { get; set; } = null!;
    }

    public class PhotoSlot
    {
        public uint Id { get; set; }
        public uint CharacterId { get; set; }
        public string Identifier { get; set; } = null!;
        public string Hash { get; set; } = null!;
    }

    public class FriendLiaison
    {
        public uint Id { get; set; }
        public uint InitiatorId { get; set; }
        public uint ReceiverId { get; set; }
    }

    public class Gift
    {
        public uint Id { get; set; }
        public uint SenderId { get; set; }
        public uint RecepientId { get; set; }
        public string Identifier { get; set; } = null!;
        public string Message { get; set; } = null!;
        public DateTime Date { get; set; }
    }

    public class OfflineMessage
    {
        public uint Id { get; set; }
        public uint SenderId { get; set; }
        public uint RecepientId { get; set; }
        public string Message { get; set; } = null!;
    }

    // Projection DTOs used by the production MariaDB adapter. Keep these
    // aligned with SharedServices/Models/OfflineMessage.cs without pulling
    // the legacy SQLite attributes into this isolated harness.
    internal class OfflineMessageRecipient
    {
        public uint RecepientId { get; set; }
    }

    internal class OfflineMessageDelivery
    {
        public uint SenderId { get; set; }
        public string SenderName { get; set; } = null!;
        public string Message { get; set; } = null!;
    }

    public class BlacklistRecord
    {
        public uint Id { get; set; }
        public uint UserId { get; set; }
        public uint ViolatorId { get; set; }
    }

}
