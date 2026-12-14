using System;

namespace pepperspray.SharedServices
{
    public class Character
    {
        public uint Id { get; set; }
        public uint UserId { get; set; }
        public uint SpouseId { get; set; }
        public string AvatarSlot { get; set; }
        public uint NumberOfSlots { get; set; }
        public DateTime LastLogin { get; set; }
        public string Name { get; set; }
        public string Sex { get; set; }
        public string Appearance { get; set; }
        public string ProfileJSON { get; set; }
    }

    internal class User
    {
        public uint Id { get; set; }
        public int AdminFlags { get; set; }
        public uint Currency { get; set; }
        public string Username { get; set; }
        public string PasswordHash { get; set; }
        public string Token { get; set; }
        public string Status { get; set; }
        public DateTime LastSeenAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public double TotalSecondsOnline { get; set; }
        public string LastEndpoints { get; set; }
    }

    public class PhotoSlot
    {
        public uint Id { get; set; }
        public uint CharacterId { get; set; }
        public string Identifier { get; set; }
        public string Hash { get; set; }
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
        public string Identifier { get; set; }
        public string Message { get; set; }
        public DateTime Date { get; set; }
    }

    public class OfflineMessage
    {
        public uint Id { get; set; }
        public uint SenderId { get; set; }
        public uint RecepientId { get; set; }
        public string Message { get; set; }
    }

    public class BlacklistRecord
    {
        public uint Id { get; set; }
        public uint UserId { get; set; }
        public uint ViolatorId { get; set; }
    }

    internal class Database
    {
        internal class NotFoundException : Exception { }
    }
}
