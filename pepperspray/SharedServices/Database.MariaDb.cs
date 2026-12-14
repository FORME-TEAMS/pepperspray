using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using Dapper;
using MySqlConnector;

namespace pepperspray.SharedServices
{
    /// <summary>
    /// MariaDB implementation of the legacy DatabaseConnection operations.
    /// Keeps the legacy method names and return semantics so the service layer
    /// can be switched without changing its feature-level call sites.
    /// </summary>
    internal sealed class MariaDbDatabaseConnection : IDisposable
    {
        private readonly MySqlConnection connection;
        private readonly bool ownsConnection;

        static MariaDbDatabaseConnection()
        {
            // The original SQLite wrapper stores DateTime as DateTime.Ticks.
            // Keep the BIGINT representation and the legacy unspecified Kind.
            SqlMapper.AddTypeHandler(new DateTimeTicksTypeHandler());
        }

        internal MariaDbDatabaseConnection(string connectionString)
            : this(new MySqlConnection(connectionString), true)
        {
        }

        // Used by isolated integration tests to shadow real tables with
        // connection-local TEMPORARY TABLEs; production uses the string ctor.
        internal MariaDbDatabaseConnection(MySqlConnection connection, bool ownsConnection)
        {
            this.connection = connection ?? throw new ArgumentNullException(nameof(connection));
            this.ownsConnection = ownsConnection;

            if (this.connection.State != ConnectionState.Open)
            {
                this.connection.Open();
            }
        }

        internal void CharacterInsert(Character ch)
        {
            this.connection.Execute(
                """
                INSERT INTO `Character`
                    (UserId, SpouseId, AvatarSlot, NumberOfSlots, LastLogin, Name, Sex, Appearance, ProfileJSON)
                VALUES
                    (@UserId, @SpouseId, @AvatarSlot, @NumberOfSlots, @LastLogin, @Name, @Sex, @Appearance, @ProfileJSON);
                """, ch);
            ch.Id = this.LastInsertedId();
        }

        internal void CharacterUpdate(Character ch)
        {
            this.connection.Execute(
                """
                UPDATE `Character`
                SET UserId=@UserId, SpouseId=@SpouseId, AvatarSlot=@AvatarSlot,
                    NumberOfSlots=@NumberOfSlots, LastLogin=@LastLogin, Name=@Name,
                    Sex=@Sex, Appearance=@Appearance, ProfileJSON=@ProfileJSON
                WHERE Id=@Id;
                """, ch);
        }

        internal void CharacterDelete(Character ch)
        {
            this.connection.Execute("DELETE FROM `Character` WHERE Id=@Id;", new { ch.Id });
        }

        internal void CharacterDeleteById(uint uid)
        {
            this.connection.Execute("DELETE FROM `Character` WHERE Id=@Id;", new { Id = uid });
        }

        internal Character CharacterFindByNameIgnoreCase(string name)
        {
            return this.FindFirst<Character>(
                """
                SELECT * FROM `Character`
                WHERE Name COLLATE utf8mb4_general_ci = @Name COLLATE utf8mb4_general_ci
                LIMIT 1;
                """, new { Name = name });
        }

        internal Character CharacterFindByName(string name)
        {
            return this.FindFirst<Character>(
                "SELECT * FROM `Character` WHERE Name=@Name LIMIT 1;", new { Name = name });
        }

        internal Character CharacterFindById(uint id)
        {
            return this.FindFirst<Character>(
                "SELECT * FROM `Character` WHERE Id=@Id LIMIT 1;", new { Id = id });
        }

        internal Character CharacterFindByIdAndUser(uint id, uint userid)
        {
            return this.FindFirst<Character>(
                "SELECT * FROM `Character` WHERE Id=@Id AND UserId=@UserId LIMIT 1;",
                new { Id = id, UserId = userid });
        }

        internal IEnumerable<Character> CharactersFindByUser(User user)
        {
            return this.connection.Query<Character>(
                "SELECT * FROM `Character` WHERE UserId=@UserId;",
                new { UserId = user.Id }).AsList();
        }

        internal void LiaisonInsert(FriendLiaison liaison)
        {
            this.connection.Execute(
                "INSERT INTO `FriendLiaison` (InitiatorId, ReceiverId) VALUES (@InitiatorId, @ReceiverId);",
                liaison);
            liaison.Id = this.LastInsertedId();
        }

        internal void LiaisonDelete(FriendLiaison liaison)
        {
            this.connection.Execute("DELETE FROM `FriendLiaison` WHERE Id=@Id;", new { liaison.Id });
        }

        internal IEnumerable<FriendLiaison> LiaisonFindByCharacter(Character character)
        {
            return this.connection.Query<FriendLiaison>(
                "SELECT * FROM `FriendLiaison` WHERE InitiatorId=@Id OR ReceiverId=@Id;",
                new { Id = character.Id }).AsList();
        }

        internal IEnumerable<FriendLiaison> LiaisonFindByParticipants(Character char1, Character char2)
        {
            return this.connection.Query<FriendLiaison>(
                """
                SELECT * FROM `FriendLiaison`
                WHERE (InitiatorId=@FirstId AND ReceiverId=@SecondId)
                   OR (InitiatorId=@SecondId AND ReceiverId=@FirstId);
                """, new { FirstId = char1.Id, SecondId = char2.Id }).AsList();
        }

        internal void LiaisonDeleteByParticipants(uint ch1, uint ch2)
        {
            this.connection.Execute(
                """
                DELETE FROM `FriendLiaison`
                WHERE (InitiatorId=@FirstId AND ReceiverId=@SecondId)
                   OR (InitiatorId=@SecondId AND ReceiverId=@FirstId);
                """, new { FirstId = ch1, SecondId = ch2 });
        }

        internal void LiaisonDeleteByParticipant(uint ch1)
        {
            this.connection.Execute(
                "DELETE FROM `FriendLiaison` WHERE InitiatorId=@Id OR ReceiverId=@Id;",
                new { Id = ch1 });
        }

        internal void PhotoSlotInsert(PhotoSlot slot)
        {
            this.connection.Execute(
                "INSERT INTO `PhotoSlot` (CharacterId, Identifier, Hash) VALUES (@CharacterId, @Identifier, @Hash);",
                slot);
            slot.Id = this.LastInsertedId();
        }

        internal void PhotoSlotUpdate(PhotoSlot slot)
        {
            this.connection.Execute(
                "UPDATE `PhotoSlot` SET CharacterId=@CharacterId, Identifier=@Identifier, Hash=@Hash WHERE Id=@Id;",
                slot);
        }

        internal void PhotoSlotDelete(PhotoSlot slot)
        {
            this.connection.Execute("DELETE FROM `PhotoSlot` WHERE Id=@Id;", new { slot.Id });
        }

        internal PhotoSlot PhotoSlotGet(Character character, string slot)
        {
            return this.FindFirst<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId AND Identifier=@Identifier LIMIT 1;",
                new { CharacterId = character.Id, Identifier = slot });
        }

        internal IEnumerable<PhotoSlot> PhotoSlotFindByCharacterId(uint id)
        {
            return this.connection.Query<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId ORDER BY Identifier;",
                new { CharacterId = id }).AsList();
        }

        internal void PhotoSlotDeleteByCharacterId(uint id)
        {
            this.connection.Execute("DELETE FROM `PhotoSlot` WHERE CharacterId=@CharacterId;", new { CharacterId = id });
        }

        internal PhotoSlot PhotoSlotFind(uint id, string slot)
        {
            return this.FindFirst<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId AND Identifier=@Identifier LIMIT 1;",
                new { CharacterId = id, Identifier = slot });
        }

        internal Gift GiftFindById(uint id)
        {
            return this.FindFirst<Gift>(
                "SELECT * FROM `Gift` WHERE Id=@Id LIMIT 1;", new { Id = id });
        }

        internal IEnumerable<Gift> GiftsFind(uint id, uint offset, uint limit)
        {
            return this.connection.Query<Gift>(
                "SELECT * FROM `Gift` WHERE RecepientId=@RecipientId ORDER BY Date DESC LIMIT @Offset, @Limit;",
                new { RecipientId = id, Offset = offset, Limit = limit }).AsList();
        }

        internal uint GiftsCount(uint id)
        {
            return this.connection.ExecuteScalar<uint>(
                "SELECT COUNT(Id) FROM `Gift` WHERE RecepientId=@RecipientId;",
                new { RecipientId = id });
        }

        internal void GiftInsert(Gift gift)
        {
            this.connection.Execute(
                """
                INSERT INTO `Gift` (SenderId, RecepientId, Identifier, Message, Date)
                VALUES (@SenderId, @RecepientId, @Identifier, @Message, @Date);
                """, gift);
            gift.Id = this.LastInsertedId();
        }

        internal void GiftDelete(Gift gift)
        {
            this.connection.Execute("DELETE FROM `Gift` WHERE Id=@Id;", new { gift.Id });
        }

        internal void UserInsert(User user)
        {
            this.connection.Execute(
                """
                INSERT INTO `User`
                    (AdminFlags, Currency, Username, PasswordHash, Token, Status,
                     LastSeenAt, CreatedAt, TotalSecondsOnline, LastEndpoints)
                VALUES
                    (@AdminFlags, @Currency, @Username, @PasswordHash, @Token, @Status,
                     @LastSeenAt, @CreatedAt, @TotalSecondsOnline, @LastEndpoints);
                """, user);
            user.Id = this.LastInsertedId();
        }

        internal void UserUpdate(User user)
        {
            this.connection.Execute(
                """
                UPDATE `User`
                SET AdminFlags=@AdminFlags, Currency=@Currency, Username=@Username,
                    PasswordHash=@PasswordHash, Token=@Token, Status=@Status,
                    LastSeenAt=@LastSeenAt, CreatedAt=@CreatedAt,
                    TotalSecondsOnline=@TotalSecondsOnline, LastEndpoints=@LastEndpoints
                WHERE Id=@Id;
                """, user);
        }

        internal void UserDelete(User user)
        {
            this.connection.Execute("DELETE FROM `User` WHERE Id=@Id;", new { user.Id });
        }

        internal User UserFind(string username)
        {
            return this.FindFirst<User>(
                "SELECT * FROM `User` WHERE Username=@Username LIMIT 1;",
                new { Username = username });
        }

        internal User UserFind(uint id)
        {
            return this.FindFirst<User>(
                "SELECT * FROM `User` WHERE Id=@Id LIMIT 1;", new { Id = id });
        }

        internal User UserFindByToken(string token)
        {
            return this.FindFirst<User>(
                "SELECT * FROM `User` WHERE Token=@Token LIMIT 1;", new { Token = token });
        }

        internal void OfflineMessageInsert(OfflineMessage msg)
        {
            this.connection.Execute(
                "INSERT INTO `OfflineMessage` (SenderId, RecepientId, Message) VALUES (@SenderId, @RecepientId, @Message);",
                msg);
            msg.Id = this.LastInsertedId();
        }

        internal IEnumerable<OfflineMessage> OfflineMessageFind(uint recipientId)
        {
            return this.connection.Query<OfflineMessage>(
                "SELECT * FROM `OfflineMessage` WHERE RecepientId=@RecipientId;",
                new { RecipientId = recipientId }).AsList();
        }

        internal void OfflineMessageDelete(uint recipientId)
        {
            this.connection.Execute(
                "DELETE FROM `OfflineMessage` WHERE RecepientId=@RecipientId;",
                new { RecipientId = recipientId });
        }

        internal IEnumerable<Character> BlacklistFindById(uint userId)
        {
            return this.connection.Query<Character>(
                """
                SELECT c.* FROM `BlacklistRecord` AS b
                INNER JOIN `Character` AS c ON b.ViolatorId=c.Id
                WHERE b.UserId=@UserId;
                """, new { UserId = userId }).AsList();
        }

        internal IEnumerable<Character> BlacklistFindByViolator(Character violator)
        {
            return this.connection.Query<Character>(
                """
                SELECT c.* FROM `BlacklistRecord` AS b
                INNER JOIN `Character` AS c ON b.UserId=c.UserId
                WHERE b.ViolatorId=@ViolatorId;
                """, new { ViolatorId = violator.Id }).AsList();
        }

        internal BlacklistRecord BlacklistFind(uint userId, uint characterId)
        {
            return this.FindFirst<BlacklistRecord>(
                """
                SELECT * FROM `BlacklistRecord`
                WHERE UserId=@UserId AND ViolatorId=@ViolatorId
                LIMIT 1;
                """, new { UserId = userId, ViolatorId = characterId });
        }

        internal void BlacklistInsert(BlacklistRecord record)
        {
            this.connection.Execute(
                "INSERT INTO `BlacklistRecord` (UserId, ViolatorId) VALUES (@UserId, @ViolatorId);",
                record);
            record.Id = this.LastInsertedId();
        }

        internal void BlacklistDelete(BlacklistRecord record)
        {
            this.connection.Execute("DELETE FROM `BlacklistRecord` WHERE Id=@Id;", new { record.Id });
        }

        private T FindFirst<T>(string sql, object parameters) where T : class
        {
            var result = this.connection.QueryFirstOrDefault<T>(sql, parameters);
            return result ?? throw new Database.NotFoundException();
        }

        private uint LastInsertedId()
        {
            return this.connection.ExecuteScalar<uint>("SELECT LAST_INSERT_ID();");
        }

        public void Dispose()
        {
            if (this.ownsConnection)
            {
                this.connection.Dispose();
            }
        }

        private sealed class DateTimeTicksTypeHandler : SqlMapper.TypeHandler<DateTime>
        {
            public override DateTime Parse(object value)
            {
                var ticks = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                return new DateTime(ticks, DateTimeKind.Unspecified);
            }

            public override void SetValue(IDbDataParameter parameter, DateTime value)
            {
                parameter.DbType = DbType.Int64;
                parameter.Value = value.Ticks;
            }
        }
    }
}
