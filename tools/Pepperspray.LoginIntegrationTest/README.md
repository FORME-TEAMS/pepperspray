# Pepperspray main-process login / MariaDB integration probe

This is a local-only integration test for an already-running Pepperspray .NET 8 server.

It creates one disposable row in the `User` table in the dedicated `pepperspray_dev` database, sends the legacy LoginServer JSON event sequence to `127.0.0.1:8082`, validates the `login response`, and verifies that the main server rotated and persisted the session token and `LastSeenAt`. It then checks that an incorrect password returns `answer=fail`, an unsupported protocol version returns `answer=expired`, and neither rejected attempt changes the valid session token or `LastSeenAt`. It deletes the temporary row in a `finally` block.

The test uses a random synthetic password-hash value. It does not use or print a real account password, password hash, or session token. It does not create a character and does not connect to CoreServer. The test account is inserted into the permanent `User` table only for the duration of the probe; do not interrupt the process. If cleanup fails, the generated username is printed so the row can be removed manually.

The database host must be loopback (`localhost`, `127.0.0.1`, or `::1`), the database name is restricted to `pepperspray_dev`, and the login target is hard-coded to loopback `127.0.0.1:8082`. The program refuses a remote database host. Do not run this against a production database.

## Preconditions

1. Start Pepperspray in Debug mode in a separate PowerShell window.
2. Keep the Chat, REST and Login listeners bound to loopback.
3. Ensure the MariaDB process variables are configured for the server window, or that the server was started with the correct local database settings.
4. Ensure `pepperspray_dev` has the seven legacy tables.

## Run

From the repository root:

```powershell
dotnet run --project .\tools\Pepperspray.LoginIntegrationTest\Pepperspray.LoginIntegrationTest.csproj
```

The program prompts for the MariaDB password using hidden console input if `PEPPERSPRAY_DB_PASSWORD` is not present in the current process environment.

## What PASS proves

- The running main LoginServer accepts the legacy `addr` and `login request` event sequence.
- The main server process executes `Database.Read` against MariaDB to find the test account.
- The main server process executes `Database.Write` to rotate and persist the session token and update `LastSeenAt`.
- The login response contains the same session token that the server persisted in MariaDB.
- An incorrect password is rejected without changing the valid session token or `LastSeenAt`.
- An unsupported protocol version is rejected with `answer=expired` before authentication.

This is not a real 3DXChat client test. It does not verify CoreServer player authentication, character selection, room entry, group membership, chat, Socket.IO proxy integration, or two-client compatibility.
