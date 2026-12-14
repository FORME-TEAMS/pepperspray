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
$env:PEPPERSPRAY_DB_HOST = '127.0.0.1'
$env:PEPPERSPRAY_DB_PORT = '3306'
$env:PEPPERSPRAY_DB_NAME = 'pepperspray_dev'
$env:PEPPERSPRAY_DB_USER = 'LifeGold'

# Enter the password without putting it in the command history or a tracked file.
$secure = Read-Host 'MariaDB password' -AsSecureString
$ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
try {
    $env:PEPPERSPRAY_DB_PASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr)
}
finally {
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr)
}

dotnet run --project .\tools\Pepperspray.DatabaseSmokeTest\Pepperspray.DatabaseSmokeTest.csproj

Remove-Item Env:PEPPERSPRAY_DB_PASSWORD
```

The password is held only in the current PowerShell process environment for the duration of the test. Do not paste it into chat or commit it. The tool does not print the connection string.

Expected final line:

```
RESULT: PASS — .NET 8 connected to MariaDB, found all seven tables, and completed an isolated Dapper round-trip.
```

A successful smoke test proves the .NET provider and local database connectivity. It does not yet prove that the legacy Pepperspray server has been converted or that its full CRUD contract works.
