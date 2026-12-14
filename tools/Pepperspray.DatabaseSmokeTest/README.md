# Pepperspray .NET 8 / MariaDB smoke test

This is a small, isolated verification tool. It does **not** replace the legacy server's SQLite implementation yet and does not modify any of the seven application tables.

It verifies:

1. .NET 8 can open a connection to the local XAMPP MariaDB instance using MySqlConnector.
2. The selected database is exactly `pepperspray_dev`.
3. All seven legacy tables are present.
4. Dapper parameter binding, INSERT, SELECT and a BIGINT .NET-tick round-trip work against a uniquely named temporary test table.
5. The temporary table is dropped in a `finally` block.

## Run on Windows PowerShell

From the repository root:

```powershell
dotnet run --project .\tools\Pepperspray.DatabaseSmokeTest\Pepperspray.DatabaseSmokeTest.csproj
```

The program prompts for the MariaDB password with hidden keyboard input. Nothing needs to be converted to an environment variable or placed in PowerShell command history. The password is not printed, stored in the repository, or included in the test output.

Optional connection overrides can be set as environment variables before running:

```powershell
$env:PEPPERSPRAY_DB_HOST = '127.0.0.1'
$env:PEPPERSPRAY_DB_PORT = '3306'
$env:PEPPERSPRAY_DB_NAME = 'pepperspray_dev'
$env:PEPPERSPRAY_DB_USER = 'LifeGold'
```

The test is intentionally restricted to the dedicated `pepperspray_dev` database and defaults to the local XAMPP endpoint.

Expected final line:

```
RESULT: PASS — .NET 8 connected to MariaDB, found all seven tables, and completed an isolated Dapper round-trip.
```

A successful smoke test proves the .NET provider and local database connectivity. It does not yet prove that the legacy Pepperspray server has been converted or that its full CRUD contract works.
