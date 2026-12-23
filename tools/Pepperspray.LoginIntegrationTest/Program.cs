using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using MySqlConnector;

const string requiredDatabase = "pepperspray_dev";
const string loginHost = "127.0.0.1";
const int loginPort = 8082;

var dbHost = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_HOST") ?? "127.0.0.1";
var dbPortText = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PORT") ?? "3306";
var dbUser = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_USER") ?? "LifeGold";
var dbName = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_NAME") ?? requiredDatabase;
var dbPassword = Environment.GetEnvironmentVariable("PEPPERSPRAY_DB_PASSWORD");

if (string.IsNullOrEmpty(dbPassword))
{
    Console.Write($"MariaDB password for {dbUser} (input hidden): ");
    dbPassword = ReadHiddenPassword();
    Console.WriteLine();
}

if (string.IsNullOrEmpty(dbPassword))
{
    Console.Error.WriteLine("FAIL: no MariaDB password provided.");
    return 2;
}

var isLoopbackDatabaseHost =
    string.Equals(dbHost, "localhost", StringComparison.OrdinalIgnoreCase) ||
    (IPAddress.TryParse(dbHost, out var parsedDatabaseAddress) &&
     IPAddress.IsLoopback(parsedDatabaseAddress));

if (!isLoopbackDatabaseHost ||
    dbName != requiredDatabase ||
    !uint.TryParse(dbPortText, out var dbPort) ||
    dbPort is 0 or > 65535)
{
    Console.Error.WriteLine(
        "FAIL: this test is restricted to a loopback MariaDB host, pepperspray_dev, and a valid TCP port.");
    return 2;
}

var connectionString = new MySqlConnectionStringBuilder
{
    Server = dbHost,
    Port = dbPort,
    Database = dbName,
    UserID = dbUser,
    Password = dbPassword,
    Pooling = false,
    SslMode = MySqlSslMode.Preferred,
    ConnectionTimeout = 5,
    DefaultCommandTimeout = 15
}.ConnectionString;

var suffix = Guid.NewGuid().ToString("N");
var testUsername = "ps_login_probe_" + suffix;
var testPasswordHash = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
var initialToken = "ps_probe_initial_" + suffix;
var createdAtTicks = DateTime.UtcNow.Ticks;

var accountInserted = false;
var testSucceeded = false;
var cleanupSucceeded = true;

try
{
    await using var database = new MySqlConnection(connectionString);
    await database.OpenAsync();

    await using (var insert = new MySqlCommand(
        """
        INSERT INTO `User`
            (AdminFlags, Currency, Username, PasswordHash, Token, Status,
             LastSeenAt, CreatedAt, TotalSecondsOnline, LastEndpoints)
        VALUES
            (0, 0, @Username, @PasswordHash, @Token, NULL,
             0, @CreatedAt, 0, '127.0.0.1');
        """, database))
    {
        insert.Parameters.AddWithValue("@Username", testUsername);
        insert.Parameters.AddWithValue("@PasswordHash", testPasswordHash);
        insert.Parameters.AddWithValue("@Token", initialToken);
        insert.Parameters.AddWithValue("@CreatedAt", createdAtTicks);
        var inserted = await insert.ExecuteNonQueryAsync();
        if (inserted != 1)
        {
            throw new InvalidOperationException("Could not create exactly one disposable login-test account.");
        }
        accountInserted = true;
    }

    Console.WriteLine("Temporary login account created in pepperspray_dev.");
    Console.WriteLine("Connecting to the main Pepperspray LoginServer at 127.0.0.1:8082.");

    var successfulResponse = await SendLoginRequestAsync(
        loginHost, loginPort, testUsername, testPasswordHash, "web");
    var answerLine = FindResponseLine(successfulResponse, "answer=");
    var responseTokenLine = FindResponseLine(successfulResponse, "token=");

    if (answerLine != "answer=ok" ||
        string.IsNullOrEmpty(responseTokenLine) ||
        responseTokenLine.Length == "token=".Length)
    {
        throw new InvalidOperationException(
            "LoginServer did not return answer=ok with a session token. Response payload was: " +
            (answerLine ?? "no answer field"));
    }

    var responseToken = responseTokenLine["token=".Length..];
    string storedToken;
    long successfulLastSeenTicks;

    await using (var verify = new MySqlCommand(
        "SELECT Token, LastSeenAt FROM `User` WHERE Username=@Username LIMIT 1;",
        database))
    {
        verify.Parameters.AddWithValue("@Username", testUsername);
        await using var reader = await verify.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("The main server removed the disposable test account unexpectedly.");
        }

        storedToken = reader.GetString(0);
        successfulLastSeenTicks = reader.GetInt64(1);
    }

    if (storedToken == initialToken ||
        storedToken != responseToken ||
        successfulLastSeenTicks <= 0)
    {
        throw new InvalidOperationException(
            "Login response and persisted session update did not match.");
    }

    Console.WriteLine("PASS: main LoginServer accepted the valid login request.");
    Console.WriteLine("PASS: main server Database.Read found the temporary account.");
    Console.WriteLine("PASS: main server Database.Write persisted a rotated session token and LastSeenAt.");
    Console.WriteLine("PASS: login response token matches the token persisted in MariaDB.");

    var invalidPasswordResponse = await SendLoginRequestAsync(
        loginHost, loginPort, testUsername, "wrong-" + testPasswordHash, "web");
    if (FindResponseLine(invalidPasswordResponse, "answer=") != "answer=fail")
    {
        throw new InvalidOperationException(
            "LoginServer did not reject the deliberately incorrect password hash.");
    }

    Console.WriteLine("PASS: invalid password receives answer=fail.");

    var unsupportedProtocolResponse = await SendLoginRequestAsync(
        loginHost, loginPort, testUsername, testPasswordHash, "0");
    if (FindResponseLine(unsupportedProtocolResponse, "answer=") != "answer=expired")
    {
        throw new InvalidOperationException(
            "LoginServer did not reject the unsupported protocol version.");
    }

    Console.WriteLine("PASS: unsupported protocol version receives answer=expired.");

    await using (var verifyAfterRejections = new MySqlCommand(
        "SELECT Token, LastSeenAt FROM `User` WHERE Username=@Username LIMIT 1;",
        database))
    {
        verifyAfterRejections.Parameters.AddWithValue("@Username", testUsername);
        await using var reader = await verifyAfterRejections.ExecuteReaderAsync();

        if (!await reader.ReadAsync() ||
            reader.GetString(0) != storedToken ||
            reader.GetInt64(1) != successfulLastSeenTicks)
        {
            throw new InvalidOperationException(
                "A rejected login attempt unexpectedly changed the stored session token or LastSeenAt.");
        }
    }

    Console.WriteLine("PASS: rejected login attempts leave the valid session token and LastSeenAt unchanged.");
    testSucceeded = true;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"FAIL: {exception.GetType().Name}: {exception.Message}");
}
finally
{
    if (accountInserted)
    {
        try
        {
            await using var cleanup = new MySqlConnection(connectionString);
            await cleanup.OpenAsync();
            await using var delete = new MySqlCommand(
                "DELETE FROM `User` WHERE Username=@Username AND PasswordHash=@PasswordHash;",
                cleanup);
            delete.Parameters.AddWithValue("@Username", testUsername);
            delete.Parameters.AddWithValue("@PasswordHash", testPasswordHash);
            var deleted = await delete.ExecuteNonQueryAsync();
            cleanupSucceeded = deleted == 1;

            if (cleanupSucceeded)
            {
                Console.WriteLine("PASS: disposable login-test account removed.");
            }
            else
            {
                Console.Error.WriteLine(
                    $"CLEANUP WARNING: expected to delete one row; verify test account '{testUsername}' manually.");
            }
        }
        catch (Exception exception)
        {
            cleanupSucceeded = false;
            Console.Error.WriteLine(
                $"CLEANUP WARNING: {exception.GetType().Name}. Remove disposable account '{testUsername}' from pepperspray_dev manually.");
        }
    }
}

if (testSucceeded && cleanupSucceeded)
{
    Console.WriteLine("RESULT: PASS — valid login, invalid-password rejection, unsupported-protocol rejection, and main-process MariaDB state checks all passed.");
    return 0;
}

Console.Error.WriteLine("RESULT: FAIL — inspect the error above. Do not treat this as a game-client compatibility test.");
return 1;

static async Task<string[]> SendLoginRequestAsync(
    string host,
    int port,
    string username,
    string passwordHash,
    string protocolVersion)
{
    using var client = new TcpClient { NoDelay = true };
    await client.ConnectAsync(host, port);
    await using var stream = client.GetStream();

    // The legacy LoginServer expects the address announcement and login request
    // as separate receive events on the same connection.
    var addressEvent = JsonSerializer.SerializeToUtf8Bytes(
        new object[] { "addr", "::ffff:127.0.0.1" });
    await stream.WriteAsync(addressEvent);
    await stream.FlushAsync();
    await Task.Delay(200);

    var loginEvent = JsonSerializer.SerializeToUtf8Bytes(
        new object[] { "login request", username, passwordHash, protocolVersion });
    await stream.WriteAsync(loginEvent);
    await stream.FlushAsync();

    var responseBytes = await ReadJsonResponseAsync(stream, TimeSpan.FromSeconds(8));
    using var responseDocument = JsonDocument.Parse(responseBytes);
    var response = responseDocument.RootElement;

    if (response.ValueKind != JsonValueKind.Array ||
        response.GetArrayLength() < 2 ||
        response[0].GetString() != "login response" ||
        response[1].ValueKind != JsonValueKind.String)
    {
        throw new InvalidOperationException("LoginServer returned an unexpected response envelope.");
    }

    return GetResponseLines(response[1].GetString() ?? string.Empty);
}

static string[] GetResponseLines(string responseText)
{
    return responseText.Split(
        new[] { '\r', '\n' },
        StringSplitOptions.RemoveEmptyEntries);
}

static string? FindResponseLine(string[] responseLines, string prefix)
{
    return responseLines.FirstOrDefault(
        line => line.StartsWith(prefix, StringComparison.Ordinal));
}

static async Task<byte[]> ReadJsonResponseAsync(NetworkStream stream, TimeSpan timeout)
{
    using var received = new MemoryStream();
    var buffer = new byte[4096];
    var deadline = DateTime.UtcNow + timeout;

    while (DateTime.UtcNow < deadline)
    {
        var remaining = deadline - DateTime.UtcNow;
        using var cancellation = new CancellationTokenSource(remaining);

        int count;
        try
        {
            count = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            if (received.Length == 0)
            {
                throw new TimeoutException("Timed out waiting for the LoginServer response.");
            }
            break;
        }

        if (count == 0)
        {
            break;
        }

        received.Write(buffer, 0, count);
        if (received.Length > 65536)
        {
            throw new InvalidDataException("LoginServer response exceeded the 64 KiB test limit.");
        }

        try
        {
            using var parsed = JsonDocument.Parse(received.ToArray());
            if (parsed.RootElement.ValueKind == JsonValueKind.Array &&
                parsed.RootElement.GetArrayLength() >= 2)
            {
                return received.ToArray();
            }
        }
        catch (JsonException)
        {
            // The JSON response may have arrived in more than one TCP read.
        }
    }

    if (received.Length == 0)
    {
        throw new IOException("LoginServer closed the connection without a response.");
    }

    // Surface a useful JSON parse error if the response was truncated.
    using (JsonDocument.Parse(received.ToArray()))
    {
    }

    return received.ToArray();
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
