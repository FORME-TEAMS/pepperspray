using Dapper;
using MySqlConnector;

const string defaultDatabase = "pepperspray_dev";

var host = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_HOST") ?? "127.0.0.1";
var portText = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PORT") ?? "3306";
var database = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_NAME") ?? defaultDatabase;
var user = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_USER") ?? "LifeGold";
var password = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PASSWORD");

if (string.IsNullOrWhiteSpace(password))
{
    Console.Write($"MariaDB password for {user} (input hidden): ");
    password = ReadHiddenPassword();
    Console.WriteLine();
}

if (string.IsNullOrWhiteSpace(password))
{
    Console.Error.WriteLine("FAIL: No MariaDB password was provided.");
    return 2;
}

if (!uint.TryParse(portText, out var port) || port is 0 or > 65535)
{
    Console.Error.WriteLine("FAIL: PEPPERSPRAY_DB_PORT must be a valid TCP port.");
    return 2;
}

if (!string.Equals(database, defaultDatabase, StringComparison.Ordinal))
{
    Console.Error.WriteLine($"FAIL: This smoke test is restricted to the dedicated '{defaultDatabase}' database.");
    return 2;
}

var builder = new MySqlConnectionStringBuilder
{
    Server = host,
    Port = port,
    Database = database,
    UserID = user,
    Password = password,
    SslMode = MySqlSslMode.None,
    ConnectionTimeout = 5,
    DefaultCommandTimeout = 10
};

try
{
    await using var connection = new MySqlConnection(builder.ConnectionString);
    await connection.OpenAsync();

    var server = await connection.QuerySingleAsync<ServerInfo>(
        """
        SELECT
            VERSION() AS Version,
            @@version_comment AS Flavor,
            @@port AS Port,
            DATABASE() AS DatabaseName;
        """);

    Console.WriteLine($"Connected: {server.Flavor} {server.Version}");
    Console.WriteLine($"Endpoint: {host}:{server.Port}; database: {server.DatabaseName}");

    var tables = (await connection.QueryAsync<string>(
        """
        SELECT TABLE_NAME
        FROM information_schema.tables
        WHERE TABLE_SCHEMA = DATABASE();
        """)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    string[] expectedTables =
    [
        "Character",
        "User",
        "PhotoSlot",
        "FriendLiaison",
        "Gift",
        "OfflineMessage",
        "BlacklistRecord"
    ];

    var missing = expectedTables.Where(table => !tables.Contains(table)).ToArray();
    if (missing.Length > 0)
    {
        Console.Error.WriteLine($"FAIL: Missing expected tables: {string.Join(", ", missing)}");
        return 1;
    }

    Console.WriteLine($"Schema check: PASS ({expectedTables.Length} legacy tables found).");

    // Exercise Dapper parameter binding, INSERT, SELECT and BIGINT .NET-tick round-trip
    // without modifying any of the seven application tables.
    var temporaryTable = "__pepperspray_smoke_" + Guid.NewGuid().ToString("N");
    var tableCreated = false;
    try
    {
        await connection.ExecuteAsync(
            $"""
            CREATE TABLE `{temporaryTable}` (
                Id BIGINT NOT NULL PRIMARY KEY,
                Payload VARCHAR(64) NOT NULL,
                CreatedTicks BIGINT NOT NULL
            ) ENGINE=InnoDB;
            """);
        tableCreated = true;

        var expectedTicks = DateTime.UtcNow.Ticks;
        await connection.ExecuteAsync(
            $"""
            INSERT INTO `{temporaryTable}` (Id, Payload, CreatedTicks)
            VALUES (@Id, @Payload, @CreatedTicks);
            """,
            new { Id = 1L, Payload = "Pepperspray .NET 8 smoke test", CreatedTicks = expectedTicks });

        var row = await connection.QuerySingleAsync<SmokeRow>(
            $"""
            SELECT Id, Payload, CreatedTicks
            FROM `{temporaryTable}`
            WHERE Id = @Id;
            """,
            new { Id = 1L });

        if (row.Id != 1L || row.Payload != "Pepperspray .NET 8 smoke test" || row.CreatedTicks != expectedTicks)
        {
            Console.Error.WriteLine("FAIL: Dapper CRUD or BIGINT tick round-trip returned unexpected data.");
            return 1;
        }

        Console.WriteLine("Dapper INSERT/SELECT and BIGINT .NET-tick round-trip: PASS.");
    }
    finally
    {
        if (tableCreated)
        {
            await connection.ExecuteAsync($"DROP TABLE IF EXISTS `{temporaryTable}`;");
        }
    }

    Console.WriteLine("RESULT: PASS — .NET 8 connected to MariaDB, found all seven tables, and completed an isolated Dapper round-trip.");
    return 0;
}
catch (Exception exception)
{
    // Do not print the connection string or environment variables.
    Console.Error.WriteLine($"FAIL: {exception.GetType().Name}: {exception.Message}");
    return 1;
}

static string ReadHiddenPassword()
{
    var characters = new List<char>();

    while (true)
    {
        var key = Console.ReadKey(intercept: true);

        if (key.Key == ConsoleKey.Enter)
        {
            break;
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (characters.Count > 0)
            {
                characters.RemoveAt(characters.Count - 1);
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar))
        {
            characters.Add(key.KeyChar);
        }
    }

    return new string(characters.ToArray());
}

internal sealed class ServerInfo
{
    public string Version { get; set; } = "";
    public string Flavor { get; set; } = "";
    public uint Port { get; set; }
    public string DatabaseName { get; set; } = "";
}

internal sealed class SmokeRow
{
    public long Id { get; set; }
    public string Payload { get; set; } = "";
    public long CreatedTicks { get; set; }
}
