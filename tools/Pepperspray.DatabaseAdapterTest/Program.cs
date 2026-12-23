using Dapper;
using MySqlConnector;
using pepperspray.SharedServices;

const string databaseName = "pepperspray_dev";
var host = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_HOST") ?? "127.0.0.1";
var portText = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PORT") ?? "3306";
var userName = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_USER") ?? "LifeGold";
var database = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_NAME") ?? databaseName;
var password = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PASSWORD");

if (string.IsNullOrEmpty(password))
{
    Console.Write($"MariaDB password for {userName} (input hidden): ");
    password = ReadHiddenPassword();
    Console.WriteLine();
}
if (string.IsNullOrEmpty(password))
{
    Console.Error.WriteLine("FAIL: no password provided.");
    return 2;
}
if (database != databaseName || !uint.TryParse(portText, out var port) || port is 0 or > 65535)
{
    Console.Error.WriteLine("FAIL: test is restricted to pepperspray_dev and a valid TCP port.");
    return 2;
}

var builder = new MySqlConnectionStringBuilder
{
    Server = host,
    Port = port,
    Database = database,
    UserID = userName,
    Password = password,
    Pooling = false,
    SslMode = MySqlSslMode.Preferred,
    ConnectionTimeout = 5,
    DefaultCommandTimeout = 15
};

try
{
    await using var connection = new MySqlConnection(builder.ConnectionString);
    await connection.OpenAsync();

    // Exercise the production Database service boundary separately. These probes
    // are read-only and use the permanent Gift table only for COUNT queries.
    Environment.SetEnvironmentVariable("PEPPERSPRAY_DB_HOST", host);
    Environment.SetEnvironmentVariable("PEPPERSPRAY_DB_PORT", portText);
    Environment.SetEnvironmentVariable("PEPPERSPRAY_DB_NAME", database);
    Environment.SetEnvironmentVariable("PEPPERSPRAY_DB_USER", userName);
    Environment.SetEnvironmentVariable("PEPPERSPRAY_DB_PASSWORD", password);

    var expectedGiftCount = await connection.ExecuteScalarAsync<uint>(
        "SELECT COUNT(Id) FROM `Gift` WHERE RecepientId=@RecipientId;",
        new { RecipientId = 0u });

    var databaseService = new Database();
    databaseService.Inject();
    var serviceReadCount = databaseService.Read(db => db.GiftsCount(0));
    Check(serviceReadCount == expectedGiftCount, "Database.Read opens and disposes a pooled MariaDB connection");

    var expectedCharacterCount = await connection.ExecuteScalarAsync<uint>(
        "SELECT COUNT(Id) FROM `Character` WHERE UserId=@UserId;",
        new { UserId = 0u });
    var materializedCharacters = databaseService.Read(
        db => db.CharactersFindByUser(new User { Id = 0 }).ToList());
    Check(materializedCharacters.Count == expectedCharacterCount,
        "Database.Read materializes IEnumerable results before disposing its connection");

    var writeProbeMatched = false;
    databaseService.Write(db => writeProbeMatched = db.GiftsCount(0) == expectedGiftCount);
    Check(writeProbeMatched, "Database.Write executes its callback through a pooled MariaDB connection (read-only probe)");

    // The old SQLite service serialized all mutating callbacks. Keep that
    // behaviour while reads may still share the reader lock.
    var activeWriters = 0;
    var maximumActiveWriters = 0;
    Parallel.For(0, 4, index =>
    {
        databaseService.Write(db =>
        {
            var active = Interlocked.Increment(ref activeWriters);
            var observed = Volatile.Read(ref maximumActiveWriters);
            while (active > observed)
            {
                var prior = Interlocked.CompareExchange(ref maximumActiveWriters, active, observed);
                if (prior == observed) break;
                observed = prior;
            }

            _ = db.GiftsCount(0);
            Thread.Sleep(20);
            Interlocked.Decrement(ref activeWriters);
        });
    });
    Check(maximumActiveWriters == 1, "Database.Write serializes mutating callbacks like legacy ReaderWriterLockSlim");

    // TEMPORARY tables shadow the seven real tables only on this connection.
    // Adapter integration tests therefore cannot alter real application rows.
    string[] ddl =
    [
        """
        CREATE TEMPORARY TABLE `User` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            AdminFlags INT NOT NULL, Currency INT UNSIGNED NOT NULL,
            Username LONGTEXT NULL, PasswordHash LONGTEXT NULL, Token LONGTEXT NULL,
            Status LONGTEXT NULL, LastSeenAt BIGINT NOT NULL, CreatedAt BIGINT NOT NULL,
            TotalSecondsOnline DOUBLE NOT NULL, LastEndpoints LONGTEXT NULL
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `Character` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            UserId INT UNSIGNED NOT NULL, SpouseId INT UNSIGNED NOT NULL,
            AvatarSlot LONGTEXT NULL, NumberOfSlots INT UNSIGNED NOT NULL,
            LastLogin BIGINT NOT NULL, Name LONGTEXT NULL, Sex LONGTEXT NULL,
            Appearance LONGTEXT NULL, ProfileJSON LONGTEXT NULL,
            KEY IX_Character_UserId (UserId), KEY IX_Character_SpouseId (SpouseId)
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `PhotoSlot` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            CharacterId INT UNSIGNED NOT NULL, Identifier LONGTEXT NULL, Hash LONGTEXT NULL,
            KEY IX_PhotoSlot_CharacterId (CharacterId)
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `FriendLiaison` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            InitiatorId INT UNSIGNED NOT NULL, ReceiverId INT UNSIGNED NOT NULL,
            KEY IX_FriendLiaison_InitiatorId (InitiatorId), KEY IX_FriendLiaison_ReceiverId (ReceiverId)
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `Gift` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            SenderId INT UNSIGNED NOT NULL, RecepientId INT UNSIGNED NOT NULL,
            Identifier LONGTEXT NULL, Message LONGTEXT NULL, Date BIGINT NOT NULL,
            KEY IX_Gift_SenderId (SenderId), KEY IX_Gift_RecepientId (RecepientId)
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `OfflineMessage` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            SenderId INT UNSIGNED NOT NULL, RecepientId INT UNSIGNED NOT NULL,
            Message LONGTEXT NULL,
            KEY IX_OfflineMessage_SenderId (SenderId), KEY IX_OfflineMessage_RecepientId (RecepientId)
        ) ENGINE=InnoDB;
        """,
        """
        CREATE TEMPORARY TABLE `BlacklistRecord` (
            Id INT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
            UserId INT UNSIGNED NOT NULL, ViolatorId INT UNSIGNED NOT NULL,
            KEY IX_BlacklistRecord_UserId (UserId), KEY IX_BlacklistRecord_ViolatorId (ViolatorId),
            UNIQUE KEY UX_BlacklistRecord_UserId_ViolatorId (UserId, ViolatorId)
        ) ENGINE=InnoDB;
        """
    ];

    foreach (var statement in ddl)
    {
        await connection.ExecuteAsync(new CommandDefinition(statement));
    }

    using var db = new MariaDbDatabaseConnection(connection, ownsConnection: false);
    RunAllAdapterChecks(db);

    Console.WriteLine("RESULT: PASS — Database service Read/Write lifecycle probes and MariaDbDatabaseConnection legacy CRUD checks passed against seven connection-local temporary tables.");
    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"FAIL: {exception.GetType().Name}: {exception.Message}");
    return 1;
}

static void RunAllAdapterChecks(MariaDbDatabaseConnection db)
{
    var baseTicks = new DateTime(638700000000000000, DateTimeKind.Unspecified);

    // User insert/find/update/delete and tick mapping.
    var user = new User
    {
        AdminFlags = 0, Currency = 17, Username = "adapter-test-" + Guid.NewGuid().ToString("N"),
        PasswordHash = "not-a-real-password-hash", Token = "adapter-token-" + Guid.NewGuid().ToString("N"),
        Status = "offline", LastSeenAt = baseTicks, CreatedAt = baseTicks.AddMinutes(-5),
        TotalSecondsOnline = 12.5, LastEndpoints = "127.0.0.1"
    };
    db.UserInsert(user);
    Check(user.Id > 0, "UserInsert sets auto-increment Id");
    Check(db.UserFind(user.Username).Id == user.Id, "UserFind(username)");
    Check(db.UserFind(user.Id).Token == user.Token, "UserFind(id)");
    Check(db.UserFindByToken(user.Token).Id == user.Id, "UserFindByToken");
    var loadedUser = db.UserFind(user.Id);
    Check(loadedUser.LastSeenAt.Ticks == baseTicks.Ticks, "User LastSeenAt BIGINT tick read");
    Check(loadedUser.CreatedAt.Ticks == user.CreatedAt.Ticks, "User CreatedAt BIGINT tick read");
    Check(loadedUser.LastSeenAt.Kind == DateTimeKind.Unspecified, "User DateTime Kind compatibility");
    user.Currency = 99;
    user.LastSeenAt = baseTicks.AddSeconds(3);
    user.CreatedAt = baseTicks.AddMinutes(2);
    db.UserUpdate(user);
    var updatedUser = db.UserFind(user.Id);
    Check(updatedUser.Currency == 99, "UserUpdate");
    Check(updatedUser.LastSeenAt.Ticks == user.LastSeenAt.Ticks, "User LastSeenAt BIGINT tick update");
    Check(updatedUser.CreatedAt.Ticks == user.CreatedAt.Ticks, "User CreatedAt BIGINT tick update");
    
    // Character CRUD, case-insensitive and exact lookup, and per-user enumeration.
    var character = new Character
    {
        UserId = user.Id, SpouseId = 0, AvatarSlot = "slot-1", NumberOfSlots = 5,
        LastLogin = baseTicks.AddHours(1), Name = "AdapterHero" + Guid.NewGuid().ToString("N")[..8],
        Sex = "Female", Appearance = "{}", ProfileJSON = "{}"
    };
    db.CharacterInsert(character);
    Check(character.Id > 0, "CharacterInsert sets auto-increment Id");
    Check(db.CharacterFindById(character.Id).Name == character.Name, "CharacterFindById");
    Check(db.CharacterFindByIdAndUser(character.Id, user.Id).Id == character.Id, "CharacterFindByIdAndUser");
    Check(db.CharacterFindByName(character.Name).Id == character.Id, "CharacterFindByName");
    Check(db.CharacterFindByNameIgnoreCase(character.Name.ToUpperInvariant()).Id == character.Id, "CharacterFindByNameIgnoreCase");
    Check(db.CharactersFindByUser(user).Any(c => c.Id == character.Id), "CharactersFindByUser");
    character.ProfileJSON = "{\"adapter\":true}";
    db.CharacterUpdate(character);
    Check(db.CharacterFindById(character.Id).ProfileJSON == character.ProfileJSON, "CharacterUpdate");
    Check(db.CharacterFindById(character.Id).LastLogin.Ticks == character.LastLogin.Ticks, "Character DateTime tick read");

    // Photo slot CRUD and ordered lookup.
    var photo = new PhotoSlot { CharacterId = character.Id, Identifier = "profile", Hash = "hash-a" };
    db.PhotoSlotInsert(photo);
    Check(photo.Id > 0, "PhotoSlotInsert sets auto-increment Id");
    Check(db.PhotoSlotGet(character, "profile").Id == photo.Id, "PhotoSlotGet");
    Check(db.PhotoSlotFind(character.Id, "profile").Id == photo.Id, "PhotoSlotFind");
    Check(db.PhotoSlotFindByCharacterId(character.Id).Any(p => p.Id == photo.Id), "PhotoSlotFindByCharacterId");
    photo.Hash = "hash-b";
    db.PhotoSlotUpdate(photo);
    Check(db.PhotoSlotFind(character.Id, "profile").Hash == "hash-b", "PhotoSlotUpdate");
    db.PhotoSlotDelete(photo);
    Check(!db.PhotoSlotFindByCharacterId(character.Id).Any(), "PhotoSlotDelete");

    // Friend liaison operations in both participant orders.
    var otherCharacter = new Character
    {
        UserId = user.Id, SpouseId = 0, AvatarSlot = "", NumberOfSlots = 5,
        LastLogin = baseTicks, Name = "AdapterOther" + Guid.NewGuid().ToString("N")[..8],
        Sex = "Male", Appearance = "{}", ProfileJSON = "{}"
    };
    db.CharacterInsert(otherCharacter);
    var liaison = new FriendLiaison { InitiatorId = character.Id, ReceiverId = otherCharacter.Id };
    db.LiaisonInsert(liaison);
    Check(db.LiaisonFindByCharacter(character).Any(x => x.Id == liaison.Id), "LiaisonFindByCharacter");
    Check(db.LiaisonFindByParticipants(character, otherCharacter).Any(), "LiaisonFindByParticipants forward");
    Check(db.LiaisonFindByParticipants(otherCharacter, character).Any(), "LiaisonFindByParticipants reverse");
    db.LiaisonDeleteByParticipants(character.Id, otherCharacter.Id);
    Check(!db.LiaisonFindByCharacter(character).Any(), "LiaisonDeleteByParticipants");
    db.LiaisonInsert(liaison);
    db.LiaisonDeleteByParticipant(character.Id);
    Check(!db.LiaisonFindByCharacter(character).Any(), "LiaisonDeleteByParticipant");

    // Gift insert, recipient paging/count, tick mapping and delete.
    var gift = new Gift
    {
        SenderId = character.Id, RecepientId = otherCharacter.Id,
        Identifier = "rose", Message = "adapter-test", Date = baseTicks.AddDays(1)
    };
    db.GiftInsert(gift);
    Check(gift.Id > 0, "GiftInsert sets auto-increment Id");
    Check(db.GiftFindById(gift.Id).Identifier == "rose", "GiftFindById");
    Check(db.GiftsCount(otherCharacter.Id) == 1, "GiftsCount");
    Check(db.GiftsFind(otherCharacter.Id, 0, 10).Single().Id == gift.Id, "GiftsFind paging");
    Check(db.GiftFindById(gift.Id).Date.Ticks == gift.Date.Ticks, "Gift DateTime tick read");
    db.GiftDelete(gift);
    Check(db.GiftsCount(otherCharacter.Id) == 0, "GiftDelete");

    // Offline messages.
    var message = new OfflineMessage
    {
        SenderId = character.Id, RecepientId = otherCharacter.Id, Message = "adapter-message"
    };
    db.OfflineMessageInsert(message);
    Check(message.Id > 0, "OfflineMessageInsert sets auto-increment Id");
    Check(db.OfflineMessageFind(otherCharacter.Id).Single().Message == message.Message, "OfflineMessageFind");
    db.OfflineMessageDelete(otherCharacter.Id);
    Check(!db.OfflineMessageFind(otherCharacter.Id).Any(), "OfflineMessageDelete");

    // Blacklist lookups intentionally preserve the legacy join semantics.
    var blacklist = new BlacklistRecord { UserId = user.Id, ViolatorId = otherCharacter.Id };
    Check(db.BlacklistInsertIfAbsent(blacklist), "BlacklistInsertIfAbsent inserts a new pair");
    Check(blacklist.Id > 0, "BlacklistInsertIfAbsent sets auto-increment Id");
    Check(!db.BlacklistInsertIfAbsent(new BlacklistRecord
    {
        UserId = user.Id, ViolatorId = otherCharacter.Id
    }), "BlacklistInsertIfAbsent ignores a duplicate pair");
    Check(db.BlacklistFind(user.Id, otherCharacter.Id).Id == blacklist.Id, "BlacklistFind");
    Check(db.BlacklistFindById(user.Id).Any(c => c.Id == otherCharacter.Id), "BlacklistFindById");
    Check(db.BlacklistFindByViolator(otherCharacter).Any(c => c.UserId == user.Id), "BlacklistFindByViolator");
    Check(db.BlacklistDeleteIfExists(user.Id, otherCharacter.Id), "BlacklistDeleteIfExists removes an existing pair");
    Check(!db.BlacklistDeleteIfExists(user.Id, otherCharacter.Id), "BlacklistDeleteIfExists reports a missing pair");
    Check(!db.BlacklistFindById(user.Id).Any(), "BlacklistDeleteIfExists leaves no blacklist row");

    // Verify that adapter commands participate in explicit InnoDB transactions.
    // These records live only in the connection-local TEMPORARY Gift table.
    var giftsBeforeTransaction = db.GiftsCount(0);
    var rolledBackGift = new Gift
    {
        SenderId = character.Id, RecepientId = 0,
        Identifier = "transaction-rollback", Message = Guid.NewGuid().ToString("N"),
        Date = baseTicks
    };

    db.BeginTransaction();
    db.GiftInsert(rolledBackGift);
    db.RollbackTransaction();
    Check(db.GiftsCount(0) == giftsBeforeTransaction,
        "MariaDB adapter rolls back every write in a transaction");

    var committedGift = new Gift
    {
        SenderId = character.Id, RecepientId = 0,
        Identifier = "transaction-commit", Message = Guid.NewGuid().ToString("N"),
        Date = baseTicks
    };

    db.BeginTransaction();
    db.GiftInsert(committedGift);
    db.CommitTransaction();
    Check(db.GiftsCount(0) == giftsBeforeTransaction + 1,
        "MariaDB adapter commits all writes in a transaction");
    db.GiftDelete(committedGift);

    // Finish by removing all remaining test records from the TEMPORARY tables.
    db.CharacterDeleteById(character.Id);
    db.CharacterDelete(otherCharacter);
    db.UserDelete(user);
}

static void Check(bool condition, string name)
{
    if (!condition)
    {
        throw new InvalidOperationException("Adapter assertion failed: " + name);
    }
    Console.WriteLine("PASS: " + name);
}

static string ReadHiddenPassword()
{
    var chars = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace)
        {
            if (chars.Count > 0) chars.RemoveAt(chars.Count - 1);
            continue;
        }
        if (!char.IsControl(key.KeyChar)) chars.Add(key.KeyChar);
    }
    return new string(chars.ToArray());
}
