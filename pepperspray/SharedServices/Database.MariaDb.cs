#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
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
        private MySqlTransaction? transaction;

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

        internal void BeginTransaction()
        {
            if (this.transaction != null)
            {
                throw new InvalidOperationException("A database transaction is already active.");
            }

            this.transaction = this.connection.BeginTransaction(IsolationLevel.ReadCommitted);
        }

        internal void CommitTransaction()
        {
            var activeTransaction = this.transaction;
            if (activeTransaction == null)
            {
                throw new InvalidOperationException("There is no active database transaction to commit.");
            }

            this.transaction = null;
            try
            {
                activeTransaction.Commit();
            }
            finally
            {
                activeTransaction.Dispose();
            }
        }

        internal void RollbackTransaction()
        {
            var activeTransaction = this.transaction;
            if (activeTransaction == null)
            {
                return;
            }

            this.transaction = null;
            try
            {
                activeTransaction.Rollback();
            }
            finally
            {
                activeTransaction.Dispose();
            }
        }

        internal void CharacterInsert(Character ch)
        {
            this.Execute(
                """
                INSERT INTO `Character`
                    (UserId, SpouseId, AvatarSlot, NumberOfSlots, LastLogin, Name, Sex, Appearance, ProfileJSON)
                VALUES
                    (@UserId, @SpouseId, @AvatarSlot, @NumberOfSlots, @LastLogin, @Name, @Sex, @Appearance, @ProfileJSON);
                """, new
            {
                ch.UserId, ch.SpouseId, ch.AvatarSlot, ch.NumberOfSlots,
                LastLogin = ch.LastLogin.Ticks, ch.Name, ch.Sex, ch.Appearance, ch.ProfileJSON
            });
            ch.Id = this.LastInsertedId();
        }

        internal void CharacterUpdate(Character ch)
        {
            this.Execute(
                """
                UPDATE `Character`
                SET UserId=@UserId, SpouseId=@SpouseId, AvatarSlot=@AvatarSlot,
                    NumberOfSlots=@NumberOfSlots, LastLogin=@LastLogin, Name=@Name,
                    Sex=@Sex, Appearance=@Appearance, ProfileJSON=@ProfileJSON
                WHERE Id=@Id;
                """, new
                {
                    ch.UserId, ch.SpouseId, ch.AvatarSlot, ch.NumberOfSlots,
                    LastLogin = ch.LastLogin.Ticks, ch.Name, ch.Sex, ch.Appearance, ch.ProfileJSON, ch.Id
                });
        }

        internal void CharacterDelete(Character ch)
        {
            this.Execute("DELETE FROM `Character` WHERE Id=@Id;", new { ch.Id });
        }

        internal void CharacterDeleteById(uint uid)
        {
            this.Execute("DELETE FROM `Character` WHERE Id=@Id;", new { Id = uid });
        }

        internal Character CharacterFindByNameIgnoreCase(string name)
        {
            return this.FindCharacter(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex, Appearance, ProfileJSON
                FROM `Character`
                WHERE Name COLLATE utf8mb4_general_ci = @Name COLLATE utf8mb4_general_ci
                LIMIT 1;
                """, new { Name = name });
        }

        internal Character CharacterFindByName(string name)
        {
            return this.FindCharacter(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex, Appearance, ProfileJSON
                FROM `Character` WHERE Name=@Name LIMIT 1;
                """, new { Name = name });
        }

        internal Character CharacterFindById(uint id)
        {
            return this.FindCharacter(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex, Appearance, ProfileJSON
                FROM `Character` WHERE Id=@Id LIMIT 1;
                """, new { Id = id });
        }

        internal Character CharacterFindByIdAndUser(uint id, uint userid)
        {
            return this.FindCharacter(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex, Appearance, ProfileJSON
                FROM `Character` WHERE Id=@Id AND UserId=@UserId LIMIT 1;
                """, new { Id = id, UserId = userid });
        }

        internal IEnumerable<Character> CharactersFindByUser(User user)
        {
            return this.Query<CharacterRow>(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex, Appearance, ProfileJSON
                FROM `Character` WHERE UserId=@UserId;
                """, new { UserId = user.Id }).Select(row => row.ToModel()).ToList();
        }

        internal void LiaisonInsert(FriendLiaison liaison)
        {
            this.Execute(
                "INSERT INTO `FriendLiaison` (InitiatorId, ReceiverId) VALUES (@InitiatorId, @ReceiverId);",
                liaison);
            liaison.Id = this.LastInsertedId();
        }

        internal void LiaisonDelete(FriendLiaison liaison)
        {
            this.Execute("DELETE FROM `FriendLiaison` WHERE Id=@Id;", new { liaison.Id });
        }

        internal IEnumerable<FriendLiaison> LiaisonFindByCharacter(Character character)
        {
            return this.Query<FriendLiaison>(
                "SELECT * FROM `FriendLiaison` WHERE InitiatorId=@Id OR ReceiverId=@Id;",
                new { Id = character.Id }).AsList();
        }

        internal IEnumerable<FriendLiaison> LiaisonFindByParticipants(Character char1, Character char2)
        {
            return this.Query<FriendLiaison>(
                """
                SELECT * FROM `FriendLiaison`
                WHERE (InitiatorId=@FirstId AND ReceiverId=@SecondId)
                   OR (InitiatorId=@SecondId AND ReceiverId=@FirstId);
                """, new { FirstId = char1.Id, SecondId = char2.Id }).AsList();
        }

        internal void LiaisonDeleteByParticipants(uint ch1, uint ch2)
        {
            this.Execute(
                """
                DELETE FROM `FriendLiaison`
                WHERE (InitiatorId=@FirstId AND ReceiverId=@SecondId)
                   OR (InitiatorId=@SecondId AND ReceiverId=@FirstId);
                """, new { FirstId = ch1, SecondId = ch2 });
        }

        internal void LiaisonDeleteByParticipant(uint ch1)
        {
            this.Execute(
                "DELETE FROM `FriendLiaison` WHERE InitiatorId=@Id OR ReceiverId=@Id;",
                new { Id = ch1 });
        }

        internal void PhotoSlotInsert(PhotoSlot slot)
        {
            this.Execute(
                "INSERT INTO `PhotoSlot` (CharacterId, Identifier, Hash) VALUES (@CharacterId, @Identifier, @Hash);",
                slot);
            slot.Id = this.LastInsertedId();
        }

        internal void PhotoSlotUpdate(PhotoSlot slot)
        {
            this.Execute(
                "UPDATE `PhotoSlot` SET CharacterId=@CharacterId, Identifier=@Identifier, Hash=@Hash WHERE Id=@Id;",
                slot);
        }

        internal void PhotoSlotDelete(PhotoSlot slot)
        {
            this.Execute("DELETE FROM `PhotoSlot` WHERE Id=@Id;", new { slot.Id });
        }

        internal PhotoSlot PhotoSlotGet(Character character, string slot)
        {
            return this.FindFirst<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId AND Identifier=@Identifier LIMIT 1;",
                new { CharacterId = character.Id, Identifier = slot });
        }

        internal IEnumerable<PhotoSlot> PhotoSlotFindByCharacterId(uint id)
        {
            return this.Query<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId ORDER BY Identifier;",
                new { CharacterId = id }).AsList();
        }

        internal void PhotoSlotDeleteByCharacterId(uint id)
        {
            this.Execute("DELETE FROM `PhotoSlot` WHERE CharacterId=@CharacterId;", new { CharacterId = id });
        }

        internal PhotoSlot PhotoSlotFind(uint id, string slot)
        {
            return this.FindFirst<PhotoSlot>(
                "SELECT * FROM `PhotoSlot` WHERE CharacterId=@CharacterId AND Identifier=@Identifier LIMIT 1;",
                new { CharacterId = id, Identifier = slot });
        }

        internal bool PhotoSlotHashIsReferenced(string hash)
        {
            return this.ExecuteScalar<uint>(
                "SELECT COUNT(*) FROM `PhotoSlot` WHERE Hash=@Hash;",
                new { Hash = hash }) > 0;
        }

        internal Gift GiftFindById(uint id)
        {
            return this.FindGift(
                """
                SELECT Id, SenderId, RecepientId, Identifier, Message, Date AS DateTicks
                FROM `Gift` WHERE Id=@Id LIMIT 1;
                """, new { Id = id });
        }

        internal IEnumerable<Gift> GiftsFind(uint id, uint offset, uint limit)
        {
            return this.Query<GiftRow>(
                """
                SELECT Id, SenderId, RecepientId, Identifier, Message, Date AS DateTicks
                FROM `Gift` WHERE RecepientId=@RecipientId
                ORDER BY Date DESC LIMIT @Offset, @Limit;
                """, new { RecipientId = id, Offset = offset, Limit = limit })
                .Select(row => row.ToModel()).ToList();
        }

        internal uint GiftsCount(uint id)
        {
            return this.ExecuteScalar<uint>(
                "SELECT COUNT(Id) FROM `Gift` WHERE RecepientId=@RecipientId;",
                new { RecipientId = id });
        }

        internal void GiftInsert(Gift gift)
        {
            this.Execute(
                """
                INSERT INTO `Gift` (SenderId, RecepientId, Identifier, Message, Date)
                VALUES (@SenderId, @RecepientId, @Identifier, @Message, @Date);
                """, new
                {
                    gift.SenderId, gift.RecepientId, gift.Identifier, gift.Message,
                    Date = gift.Date.Ticks
                });
            gift.Id = this.LastInsertedId();
        }

        internal void GiftDelete(Gift gift)
        {
            this.Execute("DELETE FROM `Gift` WHERE Id=@Id;", new { gift.Id });
        }

        internal void UserInsert(User user)
        {
            this.Execute(
                """
                INSERT INTO `User`
                    (AdminFlags, Currency, Username, PasswordHash, Token, Status,
                     LastSeenAt, CreatedAt, TotalSecondsOnline, LastEndpoints)
                VALUES
                    (@AdminFlags, @Currency, @Username, @PasswordHash, @Token, @Status,
                     @LastSeenAt, @CreatedAt, @TotalSecondsOnline, @LastEndpoints);
                """, new
                {
                    user.AdminFlags, user.Currency, user.Username, user.PasswordHash, user.Token, user.Status,
                    LastSeenAt = user.LastSeenAt.Ticks, CreatedAt = user.CreatedAt.Ticks,
                    user.TotalSecondsOnline, user.LastEndpoints
                });
            user.Id = this.LastInsertedId();
        }

        internal void UserUpdate(User user)
        {
            this.Execute(
                """
                UPDATE `User`
                SET AdminFlags=@AdminFlags, Currency=@Currency, Username=@Username,
                    PasswordHash=@PasswordHash, Token=@Token, Status=@Status,
                    LastSeenAt=@LastSeenAt, CreatedAt=@CreatedAt,
                    TotalSecondsOnline=@TotalSecondsOnline, LastEndpoints=@LastEndpoints
                WHERE Id=@Id;
                """, new
                {
                    user.AdminFlags, user.Currency, user.Username, user.PasswordHash, user.Token, user.Status,
                    LastSeenAt = user.LastSeenAt.Ticks, CreatedAt = user.CreatedAt.Ticks,
                    user.TotalSecondsOnline, user.LastEndpoints, user.Id
                });
        }

        internal void UserDelete(User user)
        {
            this.Execute("DELETE FROM `User` WHERE Id=@Id;", new { user.Id });
        }

        internal User UserFind(string username)
        {
            return this.FindUser(
                """
                SELECT Id, AdminFlags, Currency, Username, PasswordHash, Token, Status,
                       LastSeenAt AS LastSeenAtTicks, CreatedAt AS CreatedAtTicks,
                       TotalSecondsOnline, LastEndpoints
                FROM `User` WHERE Username=@Username LIMIT 1;
                """, new { Username = username });
        }

        internal User UserFind(uint id)
        {
            return this.FindUser(
                """
                SELECT Id, AdminFlags, Currency, Username, PasswordHash, Token, Status,
                       LastSeenAt AS LastSeenAtTicks, CreatedAt AS CreatedAtTicks,
                       TotalSecondsOnline, LastEndpoints
                FROM `User` WHERE Id=@Id LIMIT 1;
                """, new { Id = id });
        }

        internal User UserFindByToken(string token)
        {
            return this.FindUser(
                """
                SELECT Id, AdminFlags, Currency, Username, PasswordHash, Token, Status,
                       LastSeenAt AS LastSeenAtTicks, CreatedAt AS CreatedAtTicks,
                       TotalSecondsOnline, LastEndpoints
                FROM `User` WHERE Token=@Token LIMIT 1;
                """, new { Token = token });
        }


        /// <summary>
        /// Management-only account projection. Secret columns are selected as
        /// empty constants so this read path never fetches password hashes or tokens.
        /// </summary>
        internal IEnumerable<User> UsersFindForManagement(int limit)
        {
            return this.Query<UserRow>(
                """
                SELECT Id, AdminFlags, Currency, Username,
                       '' AS PasswordHash, '' AS Token, Status,
                       LastSeenAt AS LastSeenAtTicks, CreatedAt AS CreatedAtTicks,
                       TotalSecondsOnline, '' AS LastEndpoints
                FROM `User`
                ORDER BY Id DESC
                LIMIT @Limit;
                """, new { Limit = limit }).Select(row => row.ToModel()).ToList();
        }


        internal uint UserAdjustCurrencyForManagementIdempotent(
            string requestKeyHash,
            string payloadHash,
            uint userId,
            long delta,
            out bool replayed)
        {
            replayed = false;

            // Reservation and business mutation share this transaction. A concurrent
            // duplicate key waits for the first transaction, then observes its result.
            this.Execute(
                """
                INSERT IGNORE INTO `ManagementIdempotency`
                    (RequestKeyHash, PayloadHash, OperationType, AccountId, Delta, ResultCurrency, ResultState, CreatedAtUtc)
                VALUES
                    (@RequestKeyHash, @PayloadHash, 'currency', @AccountId, @Delta, NULL, NULL, UTC_TIMESTAMP(6));
                """,
                new
                {
                    RequestKeyHash = requestKeyHash,
                    PayloadHash = payloadHash,
                    AccountId = userId,
                    Delta = delta
                });

            var reservation = this.QueryFirstOrDefault<ManagementIdempotencyRow>(
                """
                SELECT RequestKeyHash, PayloadHash, OperationType, AccountId, Delta, ResultCurrency, ResultState
                FROM `ManagementIdempotency`
                WHERE RequestKeyHash=@RequestKeyHash
                FOR UPDATE;
                """,
                new { RequestKeyHash = requestKeyHash });

            if (reservation == null)
            {
                throw new InvalidOperationException("MariaDB did not return the idempotency reservation.");
            }

            if (!string.Equals(reservation.PayloadHash, payloadHash, StringComparison.Ordinal) ||
                !string.Equals(reservation.OperationType, "currency", StringComparison.Ordinal) ||
                reservation.AccountId != userId || reservation.Delta != delta)
            {
                throw new Database.ManagementIdempotencyConflictException();
            }

            if (reservation.ResultCurrency.HasValue)
            {
                replayed = true;
                return reservation.ResultCurrency.Value;
            }

            var updatedBalance = this.UserAdjustCurrencyForManagement(userId, delta);
            var affected = this.Execute(
                """
                UPDATE `ManagementIdempotency`
                SET ResultCurrency=@ResultCurrency, ResultState='completed'
                WHERE RequestKeyHash=@RequestKeyHash AND ResultCurrency IS NULL AND ResultState IS NULL;
                """,
                new { ResultCurrency = updatedBalance, RequestKeyHash = requestKeyHash });

            if (affected != 1)
            {
                throw new InvalidOperationException("MariaDB idempotency result could not be finalized.");
            }

            return updatedBalance;
        }

        internal uint UserAdjustCurrencyForManagement(uint userId, long delta)
        {
            var currentBalance = this.ExecuteScalar<uint?>(
                "SELECT Currency FROM `User` WHERE Id=@Id FOR UPDATE;",
                new { Id = userId });

            if (!currentBalance.HasValue)
            {
                throw new Database.NotFoundException();
            }

            var nextBalance = (long)currentBalance.Value + delta;
            if (nextBalance < 0 || nextBalance > uint.MaxValue)
            {
                throw new Database.ManagementCurrencyOutOfRangeException();
            }

            var affected = this.Execute(
                "UPDATE `User` SET Currency=@Currency WHERE Id=@Id;",
                new { Currency = (uint)nextBalance, Id = userId });

            if (affected != 1)
            {
                throw new Database.NotFoundException();
            }

            return (uint)nextBalance;
        }

        internal void UserResetLoginStatusForManagementIdempotent(
            string requestKeyHash,
            string payloadHash,
            uint userId,
            out bool replayed)
        {
            replayed = false;
            this.Execute(
                """
                INSERT IGNORE INTO `ManagementIdempotency`
                    (RequestKeyHash, PayloadHash, OperationType, AccountId, Delta, ResultCurrency, ResultState, CreatedAtUtc)
                VALUES
                    (@RequestKeyHash, @PayloadHash, 'login_status_reset', @AccountId, 0, NULL, NULL, UTC_TIMESTAMP(6));
                """,
                new { RequestKeyHash = requestKeyHash, PayloadHash = payloadHash, AccountId = userId });

            var reservation = this.QueryFirstOrDefault<ManagementIdempotencyRow>(
                """
                SELECT RequestKeyHash, PayloadHash, OperationType, AccountId, Delta, ResultCurrency, ResultState
                FROM `ManagementIdempotency`
                WHERE RequestKeyHash=@RequestKeyHash
                FOR UPDATE;
                """,
                new { RequestKeyHash = requestKeyHash });

            if (reservation == null)
            {
                throw new InvalidOperationException("MariaDB did not return the idempotency reservation.");
            }

            if (!string.Equals(reservation.PayloadHash, payloadHash, StringComparison.Ordinal) ||
                !string.Equals(reservation.OperationType, "login_status_reset", StringComparison.Ordinal) ||
                reservation.AccountId != userId)
            {
                throw new Database.ManagementIdempotencyConflictException();
            }

            if (string.Equals(reservation.ResultState, "completed", StringComparison.Ordinal))
            {
                replayed = true;
                return;
            }

            this.UserResetLoginStatusForManagement(userId);
            var affected = this.Execute(
                """
                UPDATE `ManagementIdempotency`
                SET ResultState='completed'
                WHERE RequestKeyHash=@RequestKeyHash AND ResultState IS NULL;
                """,
                new { RequestKeyHash = requestKeyHash });

            if (affected != 1)
            {
                throw new InvalidOperationException("MariaDB idempotency result could not be finalized.");
            }
        }

        internal void UserResetLoginStatusForManagement(uint userId)
        {
            var adminFlags = this.ExecuteScalar<int?>(
                "SELECT AdminFlags FROM `User` WHERE Id=@Id FOR UPDATE;",
                new { Id = userId });

            if (!adminFlags.HasValue)
            {
                throw new Database.NotFoundException();
            }

            // Match the existing in-game administrative command: accounts with
            // any admin flags must never be modified through player management.
            if (adminFlags.Value > 0)
            {
                throw new Database.ManagementProtectedAccountException();
            }

            this.Execute(
                "UPDATE `User` SET Status=NULL WHERE Id=@Id;",
                new { Id = userId });
        }

        internal User UserFindForManagement(uint id)
        {
            return this.FindUser(
                """
                SELECT Id, AdminFlags, Currency, Username,
                       '' AS PasswordHash, '' AS Token, Status,
                       LastSeenAt AS LastSeenAtTicks, CreatedAt AS CreatedAtTicks,
                       TotalSecondsOnline, '' AS LastEndpoints
                FROM `User` WHERE Id=@Id LIMIT 1;
                """, new { Id = id });
        }

        /// <summary>
        /// Management-only character projection; private profile and appearance
        /// payloads are not selected.
        /// </summary>
        internal IEnumerable<Character> CharactersFindByUserIdForManagement(uint userId)
        {
            return this.Query<CharacterRow>(
                """
                SELECT Id, UserId, SpouseId, AvatarSlot, NumberOfSlots,
                       LastLogin AS LastLoginTicks, Name, Sex,
                       '' AS Appearance, '' AS ProfileJSON
                FROM `Character`
                WHERE UserId=@UserId
                ORDER BY Id;
                """, new { UserId = userId }).Select(row => row.ToModel()).ToList();
        }

        internal void OfflineMessageInsert(OfflineMessage msg)
        {
            this.Execute(
                "INSERT INTO `OfflineMessage` (SenderId, RecepientId, Message) VALUES (@SenderId, @RecepientId, @Message);",
                msg);
            msg.Id = this.LastInsertedId();
        }

        internal IEnumerable<OfflineMessage> OfflineMessageFind(uint recipientId)
        {
            return this.Query<OfflineMessage>(
                "SELECT * FROM `OfflineMessage` WHERE RecepientId=@RecipientId ORDER BY Id ASC;",
                new { RecipientId = recipientId }).AsList();
        }

        internal IEnumerable<OfflineMessageDelivery> OfflineMessageFindForDelivery(uint recipientId)
        {
            return this.Query<OfflineMessageDelivery>(
                """
                SELECT m.SenderId, c.Name AS SenderName, m.Message
                FROM `OfflineMessage` m
                INNER JOIN `Character` c ON c.Id=m.SenderId
                WHERE m.RecepientId=@RecipientId
                ORDER BY m.Id ASC;
                """, new { RecipientId = recipientId }).AsList();
        }

        internal void OfflineMessageDelete(uint recipientId)
        {
            this.Execute(
                "DELETE FROM `OfflineMessage` WHERE RecepientId=@RecipientId;",
                new { RecipientId = recipientId });
        }

        internal HashSet<uint> OfflineMessageFindRecipients(IEnumerable<uint> recipientIds)
        {
            var ids = recipientIds.Distinct().ToArray();
            if (ids.Length == 0)
            {
                return new HashSet<uint>();
            }

            return this.Query<OfflineMessageRecipient>(
                "SELECT DISTINCT RecepientId FROM `OfflineMessage` WHERE RecepientId IN @RecipientIds;",
                new { RecipientIds = ids })
                .Select(message => message.RecepientId)
                .ToHashSet();
        }

        internal void OfflineMessageDeleteByParticipant(uint characterId)
        {
            this.Execute(
                "DELETE FROM `OfflineMessage` WHERE RecepientId=@CharacterId OR SenderId=@CharacterId;",
                new { CharacterId = characterId });
        }

        internal IEnumerable<Character> BlacklistFindById(uint userId)
        {
            return this.Query<CharacterRow>(
                """
                SELECT c.Id, c.UserId, c.SpouseId, c.AvatarSlot, c.NumberOfSlots,
                       c.LastLogin AS LastLoginTicks, c.Name, c.Sex, c.Appearance, c.ProfileJSON
                FROM `BlacklistRecord` AS b
                INNER JOIN `Character` AS c ON b.ViolatorId=c.Id
                WHERE b.UserId=@UserId;
                """, new { UserId = userId }).Select(row => row.ToModel()).ToList();
        }

        internal IEnumerable<Character> BlacklistFindByViolator(Character violator)
        {
            return this.Query<CharacterRow>(
                """
                SELECT c.Id, c.UserId, c.SpouseId, c.AvatarSlot, c.NumberOfSlots,
                       c.LastLogin AS LastLoginTicks, c.Name, c.Sex, c.Appearance, c.ProfileJSON
                FROM `BlacklistRecord` AS b
                INNER JOIN `Character` AS c ON b.UserId=c.UserId
                WHERE b.ViolatorId=@ViolatorId;
                """, new { ViolatorId = violator.Id }).Select(row => row.ToModel()).ToList();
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

        internal bool BlacklistInsertIfAbsent(BlacklistRecord record)
        {
            var affected = this.Execute(
                "INSERT IGNORE INTO `BlacklistRecord` (UserId, ViolatorId) VALUES (@UserId, @ViolatorId);",
                record);
            if (affected == 1)
            {
                record.Id = this.LastInsertedId();
                return true;
            }

            return false;
        }

        internal bool BlacklistDeleteIfExists(uint userId, uint characterId)
        {
            return this.Execute(
                "DELETE FROM `BlacklistRecord` WHERE UserId=@UserId AND ViolatorId=@ViolatorId;",
                new { UserId = userId, ViolatorId = characterId }) == 1;
        }

        internal void BlacklistDelete(BlacklistRecord record)
        {
            this.Execute("DELETE FROM `BlacklistRecord` WHERE Id=@Id;", new { record.Id });
        }

        internal void BlacklistDeleteByViolator(uint characterId)
        {
            this.Execute(
                "DELETE FROM `BlacklistRecord` WHERE ViolatorId=@CharacterId;",
                new { CharacterId = characterId });
        }

        private T FindFirst<T>(string sql, object parameters) where T : class
        {
            var result = this.QueryFirstOrDefault<T>(sql, parameters);
            return result ?? throw new Database.NotFoundException();
        }

        private User FindUser(string sql, object parameters)
        {
            var row = this.QueryFirstOrDefault<UserRow>(sql, parameters);
            return row?.ToModel() ?? throw new Database.NotFoundException();
        }

        private Character FindCharacter(string sql, object parameters)
        {
            var row = this.QueryFirstOrDefault<CharacterRow>(sql, parameters);
            return row?.ToModel() ?? throw new Database.NotFoundException();
        }

        private Gift FindGift(string sql, object parameters)
        {
            var row = this.QueryFirstOrDefault<GiftRow>(sql, parameters);
            return row?.ToModel() ?? throw new Database.NotFoundException();
        }

        private int Execute(string sql, object? parameters = null)
        {
            return this.connection.Execute(sql, parameters, this.transaction);
        }

        private IEnumerable<T> Query<T>(string sql, object? parameters = null)
        {
            return this.connection.Query<T>(sql, parameters, this.transaction);
        }

        private T? QueryFirstOrDefault<T>(string sql, object? parameters = null) where T : class
        {
            return this.connection.QueryFirstOrDefault<T>(sql, parameters, this.transaction);
        }

        private T ExecuteScalar<T>(string sql, object? parameters = null)
        {
            return this.connection.ExecuteScalar<T>(sql, parameters, this.transaction);
        }

        internal object GetManagementSchemaSnapshot()
        {
            var schemaName = this.ExecuteScalar<string>("SELECT DATABASE();");
            var serverVersion = this.ExecuteScalar<string>("SELECT VERSION();");
            var tables = this.Query<ManagementSchemaTable>(
                """
                SELECT TABLE_NAME AS TableName, ENGINE AS Engine
                FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_TYPE = 'BASE TABLE'
                ORDER BY TABLE_NAME;
                """).ToArray();
            var columns = this.Query<ManagementSchemaColumn>(
                """
                SELECT
                    COLUMN_NAME AS ColumnName,
                    DATA_TYPE AS DataType,
                    COLUMN_TYPE AS ColumnType,
                    CASE WHEN COLUMN_TYPE LIKE '%unsigned%' THEN 1 ELSE 0 END AS IsUnsigned,
                    IS_NULLABLE AS IsNullable,
                    CHARACTER_MAXIMUM_LENGTH AS CharacterMaximumLength,
                    DATETIME_PRECISION AS DatetimePrecision,
                    CHARACTER_SET_NAME AS CharacterSetName,
                    COLLATION_NAME AS CollationName
                FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'ManagementIdempotency';
                """).ToArray();
            var indexes = this.Query<ManagementSchemaIndex>(
                """
                SELECT
                    INDEX_NAME AS IndexName,
                    COLUMN_NAME AS ColumnName,
                    SEQ_IN_INDEX AS SequenceInIndex,
                    NON_UNIQUE AS NonUnique
                FROM information_schema.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'ManagementIdempotency'
                ORDER BY INDEX_NAME, SEQ_IN_INDEX;
                """).ToArray();

            var requiredTables = new[]
            {
                "Character", "User", "PhotoSlot", "FriendLiaison",
                "Gift", "OfflineMessage", "BlacklistRecord", "ManagementIdempotency"
            };
            var requiredLedgerColumns = new[]
            {
                "RequestKeyHash", "PayloadHash", "OperationType", "AccountId",
                "Delta", "ResultCurrency", "ResultState", "CreatedAtUtc"
            };
            var existingTableSet = new HashSet<string>(
                tables.Select(table => table.TableName),
                StringComparer.OrdinalIgnoreCase);
            var missingTables = requiredTables.Where(table => !existingTableSet.Contains(table)).ToArray();
            var missingLedgerColumns = requiredLedgerColumns
                .Where(column => !columns.Any(actual =>
                    string.Equals(actual.ColumnName, column, StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            var expectedColumns = new[]
            {
                new { Name = "RequestKeyHash", DataType = "char", ColumnType = "char(64)", Nullable = "NO", Length = (long?)64, DatePrecision = (long?)null, Charset = "ascii", Collation = "ascii_bin", Unsigned = false },
                new { Name = "PayloadHash", DataType = "char", ColumnType = "char(64)", Nullable = "NO", Length = (long?)64, DatePrecision = (long?)null, Charset = "ascii", Collation = "ascii_bin", Unsigned = false },
                new { Name = "OperationType", DataType = "varchar", ColumnType = "varchar(32)", Nullable = "NO", Length = (long?)32, DatePrecision = (long?)null, Charset = "ascii", Collation = "ascii_bin", Unsigned = false },
                new { Name = "AccountId", DataType = "int", ColumnType = "int unsigned", Nullable = "NO", Length = (long?)null, DatePrecision = (long?)null, Charset = (string?)null, Collation = (string?)null, Unsigned = true },
                new { Name = "Delta", DataType = "bigint", ColumnType = "bigint", Nullable = "NO", Length = (long?)null, DatePrecision = (long?)null, Charset = (string?)null, Collation = (string?)null, Unsigned = false },
                new { Name = "ResultCurrency", DataType = "int", ColumnType = "int unsigned", Nullable = "YES", Length = (long?)null, DatePrecision = (long?)null, Charset = (string?)null, Collation = (string?)null, Unsigned = true },
                new { Name = "ResultState", DataType = "varchar", ColumnType = "varchar(24)", Nullable = "YES", Length = (long?)24, DatePrecision = (long?)null, Charset = "ascii", Collation = "ascii_bin", Unsigned = false },
                new { Name = "CreatedAtUtc", DataType = "datetime", ColumnType = "datetime", Nullable = "NO", Length = (long?)null, DatePrecision = (long?)6, Charset = (string?)null, Collation = (string?)null, Unsigned = false }
            };
            var incompatibleLedgerColumns = expectedColumns
                .Where(expected =>
                {
                    var actual = columns.FirstOrDefault(column =>
                        string.Equals(column.ColumnName, expected.Name, StringComparison.OrdinalIgnoreCase));
                    return actual != null &&
                        (!string.Equals(actual.DataType, expected.DataType, StringComparison.OrdinalIgnoreCase) ||
                         (actual.IsUnsigned != 0) != expected.Unsigned ||
                         !string.Equals(actual.IsNullable, expected.Nullable, StringComparison.OrdinalIgnoreCase) ||
                         actual.CharacterMaximumLength != expected.Length ||
                         actual.DatetimePrecision != expected.DatePrecision ||
                         !string.Equals(actual.CharacterSetName, expected.Charset, StringComparison.OrdinalIgnoreCase) ||
                         !string.Equals(actual.CollationName, expected.Collation, StringComparison.OrdinalIgnoreCase));
                })
                .Select(expected => expected.Name)
                .ToArray();

            var primaryKeyColumns = indexes
                .Where(index => string.Equals(index.IndexName, "PRIMARY", StringComparison.OrdinalIgnoreCase))
                .OrderBy(index => index.SequenceInIndex)
                .Select(index => index.ColumnName)
                .ToArray();
            var primaryKeyReady = primaryKeyColumns.Length == 1 &&
                string.Equals(primaryKeyColumns[0], "RequestKeyHash", StringComparison.OrdinalIgnoreCase);
            var accountCreatedIndex = indexes
                .Where(index => string.Equals(index.IndexName, "IX_ManagementIdempotency_AccountCreated", StringComparison.OrdinalIgnoreCase))
                .OrderBy(index => index.SequenceInIndex)
                .ToArray();
            var accountCreatedIndexReady =
                accountCreatedIndex.Select(index => index.ColumnName)
                    .SequenceEqual(new[] { "AccountId", "CreatedAtUtc" }, StringComparer.OrdinalIgnoreCase) &&
                accountCreatedIndex.All(index => index.NonUnique == 1);

            var nonTransactionalTables = tables
                .Where(table => requiredTables.Contains(table.TableName, StringComparer.OrdinalIgnoreCase) &&
                    !string.Equals(table.Engine, "InnoDB", StringComparison.OrdinalIgnoreCase))
                .Select(table => new { table = table.TableName, engine = table.Engine ?? "unknown" })
                .ToArray();

            return new
            {
                schema = schemaName,
                serverVersion,
                tableCount = tables.Length,
                requiredTables,
                missingTables,
                missingLedgerColumns,
                incompatibleLedgerColumns,
                primaryKeyColumns,
                primaryKeyReady,
                accountCreatedIndexReady,
                nonTransactionalTables,
                ready = missingTables.Length == 0 &&
                    missingLedgerColumns.Length == 0 &&
                    incompatibleLedgerColumns.Length == 0 &&
                    primaryKeyReady &&
                    accountCreatedIndexReady &&
                    nonTransactionalTables.Length == 0
            };
        }

        private sealed class ManagementSchemaTable
        {
            public string TableName { get; set; } = null!;
            public string? Engine { get; set; }
        }

        private sealed class ManagementSchemaColumn
        {
            public string ColumnName { get; set; } = null!;
            public string DataType { get; set; } = null!;
            public string ColumnType { get; set; } = null!;
            public int IsUnsigned { get; set; }
            public string IsNullable { get; set; } = null!;
            public long? CharacterMaximumLength { get; set; }
            public long? DatetimePrecision { get; set; }
            public string? CharacterSetName { get; set; }
            public string? CollationName { get; set; }
        }

        private sealed class ManagementSchemaIndex
        {
            public string IndexName { get; set; } = null!;
            public string ColumnName { get; set; } = null!;
            public int SequenceInIndex { get; set; }
            public int NonUnique { get; set; }
        }

        internal object? ManagementIdempotencyFindForManagement(string requestKeyHash)
        {
            var row = this.QueryFirstOrDefault<ManagementIdempotencyRow>(
                """
                SELECT OperationType, AccountId, Delta, ResultCurrency, ResultState, CreatedAtUtc
                FROM `ManagementIdempotency`
                WHERE RequestKeyHash=@RequestKeyHash
                LIMIT 1;
                """,
                new { RequestKeyHash = requestKeyHash });

            if (row == null)
            {
                return null;
            }

            return new
            {
                operationType = row.OperationType,
                accountId = row.AccountId,
                delta = row.OperationType == "currency" ? row.Delta : (long?)null,
                currency = row.ResultCurrency,
                state = row.ResultState ?? "pending",
                createdAtUtc = row.CreatedAtUtc
            };
        }

        private sealed class ManagementIdempotencyRow
        {
            public string RequestKeyHash { get; set; } = null!;
            public string PayloadHash { get; set; } = null!;
            public string OperationType { get; set; } = null!;
            public uint AccountId { get; set; }
            public long Delta { get; set; }
            public uint? ResultCurrency { get; set; }
            public string? ResultState { get; set; }
            public DateTime CreatedAtUtc { get; set; }
        }

        private sealed class UserRow
        {
            public uint Id { get; set; }
            public int AdminFlags { get; set; }
            public uint Currency { get; set; }
            public string Username { get; set; } = null!;
            public string PasswordHash { get; set; } = null!;
            public string Token { get; set; } = null!;
            public string Status { get; set; } = null!;
            public long LastSeenAtTicks { get; set; }
            public long CreatedAtTicks { get; set; }
            public double TotalSecondsOnline { get; set; }
            public string LastEndpoints { get; set; } = null!;

            public User ToModel() => new User
            {
                Id = this.Id, AdminFlags = this.AdminFlags, Currency = this.Currency,
                Username = this.Username, PasswordHash = this.PasswordHash, Token = this.Token,
                Status = this.Status,
                LastSeenAt = new DateTime(this.LastSeenAtTicks, DateTimeKind.Unspecified),
                CreatedAt = new DateTime(this.CreatedAtTicks, DateTimeKind.Unspecified),
                TotalSecondsOnline = this.TotalSecondsOnline, LastEndpoints = this.LastEndpoints
            };
        }

        private sealed class CharacterRow
        {
            public uint Id { get; set; }
            public uint UserId { get; set; }
            public uint SpouseId { get; set; }
            public string AvatarSlot { get; set; } = null!;
            public uint NumberOfSlots { get; set; }
            public long LastLoginTicks { get; set; }
            public string Name { get; set; } = null!;
            public string Sex { get; set; } = null!;
            public string Appearance { get; set; } = null!;
            public string ProfileJSON { get; set; } = null!;

            public Character ToModel() => new Character
            {
                Id = this.Id, UserId = this.UserId, SpouseId = this.SpouseId,
                AvatarSlot = this.AvatarSlot, NumberOfSlots = this.NumberOfSlots,
                LastLogin = new DateTime(this.LastLoginTicks, DateTimeKind.Unspecified),
                Name = this.Name, Sex = this.Sex, Appearance = this.Appearance,
                ProfileJSON = this.ProfileJSON
            };
        }

        private sealed class GiftRow
        {
            public uint Id { get; set; }
            public uint SenderId { get; set; }
            public uint RecepientId { get; set; }
            public string Identifier { get; set; } = null!;
            public string Message { get; set; } = null!;
            public long DateTicks { get; set; }

            public Gift ToModel() => new Gift
            {
                Id = this.Id, SenderId = this.SenderId, RecepientId = this.RecepientId,
                Identifier = this.Identifier, Message = this.Message,
                Date = new DateTime(this.DateTicks, DateTimeKind.Unspecified)
            };
        }

        private uint LastInsertedId()
        {
            return this.ExecuteScalar<uint>("SELECT LAST_INSERT_ID();");
        }

        public void Dispose()
        {
            try
            {
                this.RollbackTransaction();
            }
            finally
            {
                if (this.ownsConnection)
                {
                    this.connection.Dispose();
                }
            }
        }

    }
}
