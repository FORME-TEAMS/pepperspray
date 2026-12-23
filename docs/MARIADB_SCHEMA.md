# Pepperspray Remastered — MariaDB schema mapping

## Source inventory

This schema is derived from the original classes in `pepperspray/SharedServices/Models` and the CRUD/query methods in `pepperspray/SharedServices/Database.cs`.

| MariaDB table | Original model | Primary key | Indexed fields from SQLite attributes |
|---|---|---|---|
| `Character` | `Character` | `Id` | `UserId`, `SpouseId` |
| `User` | `User` | `Id` | none declared |
| `PhotoSlot` | `PhotoSlot` | `Id` | `CharacterId` |
| `FriendLiaison` | `FriendLiaison` | `Id` | canonical unique pair `(InitiatorId, ReceiverId)` after migration 004 |
| `Gift` | `Gift` | `Id` | `SenderId`, `RecepientId` |
| `OfflineMessage` | `OfflineMessage` | `Id` | `SenderId`, `RecepientId` |
| `BlacklistRecord` | `BlacklistRecord` | `Id` | `UserId`, `ViolatorId`; unique pair `(UserId, ViolatorId)` after migration 003 |

## Type mapping

- C# `uint` → MariaDB `INT UNSIGNED`.
- C# `int` → `INT`.
- C# `double` → `DOUBLE`.
- C# `string` → `LONGTEXT NULL`, because the legacy models do not declare maximum lengths.
- C# `DateTime` → `BIGINT` containing .NET ticks. The original SQLite wrapper's `SQLiteConnection(string databasePath, bool storeDateTimeAsTicks = true)` constructor defaults to ticks. A future Dapper adapter must explicitly convert `DateTime.Ticks` to/from `BIGINT`; it must not rely on implicit DateTime mapping.

DateTime tick fields are `Character.LastLogin`, `Gift.Date`, `User.LastSeenAt`, and `User.CreatedAt`.

## Compatibility choices

1. Preserve original table and property names, including the legacy spelling `RecepientId`.
2. Preserve declared primary keys and non-unique indexes.
3. Do not introduce foreign keys, cascading deletes, or unique constraints in this first schema: the original model declarations do not specify them, and they could change legacy behavior.
4. Use `utf8mb4_bin` at table level to avoid silently making ordinary string comparisons case-insensitive. The legacy query `CharacterFindByNameIgnoreCase` needs an explicit case-insensitive SQL comparison in the MariaDB implementation.
5. The initial migration is idempotent for table creation (`CREATE TABLE IF NOT EXISTS`) but does not alter existing tables. Review any pre-existing objects before applying it.

## Apply migrations to the server database

Both migration files deliberately omit a hard-coded `USE` statement. Select the target schema in the MariaDB client command; it must be exactly the same schema configured through `PEPPERSPRAY_DB_NAME` for the server process. The example below uses `pepperspray_dev`; replace that name if the server is configured to use another schema.

From the repository root in PowerShell, apply migrations in order:

```powershell
$mysql = 'C:\xampp\mysql\bin\mysql.exe'
Get-Content -Raw .\database\migrations\001_initial_schema.sql |
  & $mysql -h 127.0.0.1 -P 3306 -u LifeGold -p pepperspray_dev
if ($LASTEXITCODE -ne 0) { throw 'Migration 001 failed.' }
Get-Content -Raw .\database\migrations\002_management_idempotency.sql |
  & $mysql -h 127.0.0.1 -P 3306 -u LifeGold -p pepperspray_dev
if ($LASTEXITCODE -ne 0) { throw 'Migration 002 failed.' }
```

The password is entered interactively. Do not place it in the command line, repository, or logs. Do not apply migration 002 to a different schema from migration 001 or the server runtime schema.

After applying, verify the seven tables:

```sql
SHOW TABLES;
SHOW CREATE TABLE Character;
SHOW CREATE TABLE User;
```

This schema is a first compatibility baseline, not proof that the .NET server is already connected. Application-level CRUD, transaction, date round-trip, collation, and client/server compatibility tests are still required.


## Management idempotency storage

Migration `002_management_idempotency.sql` adds `ManagementIdempotency` for administrative currency adjustments and login-status resets. The primary key is the SHA-256 digest of the caller's idempotency key; a second digest binds the key to the account, delta and reason. The resulting currency balance is stored in the same InnoDB transaction as the balance update. No foreign key is added, preserving the existing schema's compatibility policy.

Rows are not automatically expired. Deleting a row makes its key reusable and can permit an old retry to apply a second time, so retention must be an explicit operational decision.


The management ledger distinguishes operations using `OperationType` and stores a completion marker in `ResultState`. Both currency adjustments and login-status resets store their idempotency reservation and business mutation in the same InnoDB transaction.


Management operation status lookup reads the ledger by the SHA-256 digest of the supplied idempotency key. It returns operation type, account, stored result state, and currency result where applicable; it never returns the original key or request payload.


## Read-only runtime schema readiness check

The authenticated management endpoint `GET /api/database/schema` reports the selected schema and server version, base-table count, missing required tables and ledger columns, incompatible ledger column definitions, primary-key shape, the account/created-time index, and non-InnoDB required tables. `ready` is true only when the seven legacy tables and the ledger match the required transactional schema. This endpoint is diagnostic only: it does not apply migrations, alter tables, or expose connection credentials. Use it after applying migrations 001 and 002 and before enabling administrative writes.


The schema readiness response also includes the MariaDB server version and checks that every required game/idempotency table uses InnoDB. Missing tables, missing idempotency columns, or a non-InnoDB engine cause `ready` to be false. Transactional administrative writes must not be enabled against non-transactional versions of these tables.


## Friend-link uniqueness

Migration `004_friend_liaison_pair_uniqueness.sql` removes duplicate undirected character pairs, normalizes each surviving row so `InitiatorId` is the lower ID and `ReceiverId` is the higher ID, then adds a unique composite index. The service writes new relationships in the same canonical order. Apply migration 004 after migration 003 to the schema selected by `PEPPERSPRAY_DB_NAME`. The legacy SQLite adapter performs equivalent deduplication, normalization, and unique-index creation when opening its database. Apply this migration during a maintenance window so no older server process can insert relationships while normalization is in progress.


## Blacklist uniqueness

Migration `003_blacklist_pair_uniqueness.sql` removes duplicate account/character ignore pairs while retaining the oldest row, then adds a unique composite index. Apply it after migrations 001 and 002 to the same schema selected by `PEPPERSPRAY_DB_NAME`. The legacy SQLite adapter performs the equivalent deduplication and unique-index creation when opening its database.
