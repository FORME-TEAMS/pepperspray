# MariaDB legacy database adapter integration test

This project compiles `pepperspray/SharedServices/Database.MariaDb.cs` and `Database.MariaDb.Service.cs` directly. It checks the production `Database.Read`/`Write` connection lifecycle with read-only probes (including enumeration after the callback connection is disposed), then exercises the adapter legacy CRUD method surface.

It opens a connection to the dedicated `pepperspray_dev` database, then creates seven **connection-local TEMPORARY tables** with the production table names. In MariaDB, these temporary tables shadow permanent tables only on the current connection. All test inserts, updates and deletes therefore occur only in temporary tables and are discarded when the connection closes.

Coverage includes:

- User insert/find by username, id and token, update/delete, DateTime tick round-trip.
- Character insert/update/delete/find, case-insensitive name lookup, per-user listing, DateTime tick round-trip.
- PhotoSlot insert/update/delete/find/list.
- FriendLiaison insert/find in either participant order/delete by pair or participant.
- Gift insert/find/list/count/delete and DateTime tick round-trip.
- OfflineMessage insert/find/delete.
- Blacklist insert/find/list/delete, preserving the original join semantics.

## Run

From the repository root in PowerShell:

```powershell
dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj
```

The program prompts for the MariaDB password using hidden console input. It defaults to `127.0.0.1:3306`, database `pepperspray_dev`, user `LifeGold`. The test rejects a database name other than `pepperspray_dev`.

The production `Database.MariaDb.Service.cs` preserves the legacy callback boundary and creates/disposes one adapter per operation, relying on MySqlConnector pooling. The existing old-style main project still compiles the SQLite `Database.cs`; the upcoming SDK-style .NET 8 project conversion must explicitly exclude that legacy file and compile the MariaDB service instead. This harness validates the new service boundary independently of the full server build.
