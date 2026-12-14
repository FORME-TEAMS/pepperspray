# Direct .NET 8 + MariaDB Migration Plan

**Branch:** `recovery/direct-net8-mariadb`  
**Decision:** Direct modernization of the existing main server project  
**Server OS:** Windows only  
**Target framework:** `net8.0`  
**Database:** MariaDB  
**Status:** MariaDB adapter/service boundary passed 47 owner-run assertions; side-by-side SDK-style `net8.0-windows` x64 project and adapter harness both restore/build successfully on Windows CI and on the owner's Windows machine; server startup remains pending

## 1. Goal

Convert the existing Pepperspray main server in place. Preserve its existing domain and service behaviour and client/server wire protocol while replacing obsolete project/build infrastructure and SQLite persistence.

This is not a clean-room rewrite and not a second server implementation.

## 2. Confirmed baseline

The preserved legacy project is an old-style C# project. A side-by-side SDK-style conversion has now been added as `pepperspray/pepperspray.net8.csproj`; the original project remains untouched until the new project builds. The legacy project is:

- `pepperspray/pepperspray.csproj`
- `TargetFrameworkVersion=v4.6.1`
- explicit `Compile` entries
- explicit assembly `Reference` entries and HintPaths
- legacy `pepperspray/packages.config`
- Debug `PlatformTarget=x86`
- REST listener references WatsonWebserver 2.1.7 and HttpMultipartParser
- the main project contains machine-specific HintPaths for `Spike.Runtime.dll`, `ThreeDXChat.Networking.dll` and `UnityEngine.dll`
- `Spike.Runtime.dll` is not present in the tracked baseline tree
- the project has tracked copies of `ThreeDXChat.Networking.dll` and `UnityEngine.dll`; their actual use and rights have not been verified

The current database code is in `pepperspray/SharedServices/Database.cs` and `pepperspray/CIO/SQLite.cs`. The Database constructor currently creates these tables:

1. `Character`
2. `User`
3. `PhotoSlot`
4. `FriendLiaison`
5. `Gift`
6. `OfflineMessage`
7. `BlacklistRecord`

The game plugin remains a separate .NET Framework 4.0 project. The Socket.IO proxy remains a separate Node.js project.

## 3. Workstream A — direct project conversion

### Local SDK selection

The owner has .NET SDKs 8.0.428, 9.0.315 and 10.0.301 installed, plus .NET 8 runtime 8.0.34. The shell initially selected SDK 10.0.301 because no repository `global.json` was present. A root `global.json` now pins SDK 8.0.428 with `rollForward: latestPatch` so this repository consistently uses the selected .NET 8 SDK. From the repository root, verify with `dotnet --version`. This confirms tool availability only, not project restore/build.

### A1. Dependency and source-usage audit

- Enumerate every project assembly reference and package.
- Search source usage of `Spike.Runtime`, `ThreeDXChat.Networking`, `UnityEngine`, WatsonWebserver, HttpMultipartParser and framework-only APIs.
- Classify each dependency: used, unused, replaceable, proprietary/external, or unresolved.
- Verify origin and permitted use of game-related binaries.
- Do not download random DLLs or fabricate placeholder assemblies.

**Exit:** a dependency matrix with source references and a documented resolution for every blocking dependency.

### A2. Convert the existing main project

- Convert `pepperspray.csproj` from old MSBuild XML to SDK-style.
- Set `TargetFramework` to `net8.0`.
- Keep implicit usings and nullable reference types disabled initially to avoid unrelated source churn.
- Preserve namespaces, assembly name and existing source files.
- Set an explicit x64 build target after checking all native/runtime dependencies.
- Replace `packages.config` with `PackageReference` only after package compatibility is checked.
- Remove old framework references only when the replacement is in the .NET 8 shared framework or a compatible NuGet package.
- Keep the plugin and proxy out of this project conversion.

**Exit:** project restore succeeds and the main server builds on Windows, or every remaining compiler blocker is reproducible and isolated.

### A3. Resolve compatibility errors

- Address compiler errors by category, not by broad search/replace.
- Keep serialization formats and protocol messages unchanged.
- Add regression tests for any changed behaviour.
- Avoid changing login/token algorithms until the protocol and stored-data compatibility path is documented.

**Exit:** build succeeds and protocol serialization regression tests pass.

## 4. Workstream B — MariaDB persistence

### Schema baseline prepared

The owner created `pepperspray_dev` as `LifeGold` and successfully created/dropped a temporary table in it. Source inspection covered the seven original models and their declared indexes. Added `database/migrations/001_initial_schema.sql` and `docs/MARIADB_SCHEMA.md`. The DDL preserves original names and indexes, does not invent foreign keys/unique constraints, uses `utf8mb4_bin` to avoid changing legacy string equality semantics, and stores the original SQLite DateTime tick representation in BIGINT columns. The owner applied the migration and verified seven tables with `SHOW TABLES`. This verifies table presence only; column/index details, .NET connectivity and CRUD are not yet tested.

An isolated .NET 8 smoke-test console project has been added at `tools/Pepperspray.DatabaseSmokeTest`. It uses MySqlConnector 2.6.2 and Dapper 2.1.66 to check the connection, expected tables and a temporary-table Dapper insert/select plus BIGINT tick round-trip. It now prompts for the password using hidden console input, avoiding a PowerShell environment-variable conversion. It is not the main server and has not yet passed on the owner's machine.



### Local XAMPP database

The owner reports that the XAMPP database service is working; the XAMPP Control Panel labels the module `MySQL`. The owner successfully ran the MariaDB CLI query and returned `10.11.16-MariaDB`, `MariaDB Server`, port `3306`. This verifies the local server engine/version and CLI query. It does not yet prove that the Pepperspray .NET process can connect. XAMPP is suitable for local development/testing; it should not automatically be treated as the hardened permanent production hosting setup.

For reference, the query used was:

```sql
SELECT VERSION() AS server_version,
       @@version_comment AS server_flavor,
       @@port AS server_port;
```

Record the result without sharing credentials. Keep the initial database bound to localhost.

Official reference: https://www.apachefriends.org/faq_windows


### B1. Model and schema inventory

For each SQLite model, document:
- property and column names;
- data types, nullability and defaults;
- primary/foreign keys;
- unique constraints and indexes;
- date/time and binary/photo storage representation;
- existing query ordering and pagination behaviour.

Inspect every method on `DatabaseConnection`; do not infer schema only from table names.

### B2. Provider and adapter

- Provider selected for the isolated adapter: MySqlConnector 2.6.2 + Dapper 2.1.66; adapter CRUD harness passed 43 owner-run assertions across seven temporary tables.
- Added `pepperspray/SharedServices/Database.MariaDb.Service.cs` as the .NET 8 implementation of the legacy `Database` service boundary. It retains the `Read`/`Write` callback pattern used by feature services, creates one adapter per callback, and disposes it at callback completion so MySqlConnector returns the physical connection to its provider-managed pool.
- The adapter methods materialize query results before returning; this is required because the service disposes the connection at the end of each callback.
- Connection settings are read from process environment variables: `PEPPERSPRAY_DB_HOST` (default `127.0.0.1`), `PEPPERSPRAY_DB_PORT` (default `3306`), `PEPPERSPRAY_DB_NAME`, `PEPPERSPRAY_DB_USER`, and `PEPPERSPRAY_DB_PASSWORD`. The schema, username and password are required; do not store the password in Git or the sample XML.
- The adapter test harness performs three read-only service probes (`Database.Read`, a materialized `IEnumerable` returned from `Read`, and `Database.Write`), then runs the CRUD suite against connection-local temporary tables. The Database wrapper now also uses `ReaderWriterLockSlim` to preserve exclusive writes as in the old service; a fourth concurrency assertion has been added. The earlier three probes plus 43 CRUD assertions passed (46 total); the new 47th assertion is compiled in CI but awaits owner execution.
- The old-style main csproj still compiles the SQLite `Database.cs`. During SDK-style conversion, exclude `SharedServices/Database.cs` and include `Database.MariaDb.Service.cs` plus `Database.MariaDb.cs`; do not compile both `Database` implementations together.
- Keep parameterized SQL for every value. Review transaction boundaries for multi-table operations as part of feature-level integration.
- Use provider pooling and bounded connection/command timeouts. The current wrapper preserves the synchronous legacy service API; async conversion is a separate compatibility task, not a reason to block this boundary change.

### B3. Migrations and data transfer

- Create versioned SQL migrations for the MariaDB schema.
- Create a repeatable SQLite export/import utility.
- Validate row counts and representative records after import.
- Test duplicate handling, foreign keys, rollback and restart persistence.
- Keep original SQLite database backups untouched until migration acceptance.

**Exit:** CRUD parity for all seven entity groups, repeatable import, and integration tests passing against a real MariaDB instance.

## 5. Workstream C — server runtime and protocol

- Preserve login, chat and REST endpoint contracts during initial conversion.
- Verify listener bind addresses and ports.
- Test TCP message framing explicitly; TCP reads may split or combine application messages.
- Test login, reconnect, character load, room entry, presence and chat with an authorized client or a deterministic test harness.
- Keep the Socket.IO proxy unchanged until its upstream protocol has passing integration tests.

**Exit:** clean local Windows startup and repeatable protocol tests.

## 6. Security gates

- Keep listeners bound to loopback during development.
- Do not log passwords, password hashes, tokens, cookies or raw private payloads.
- Review MD5-based password/token code before any public operation; preserve compatibility only in a controlled migration path.
- Store secrets outside source control, preferably in Windows-protected configuration or environment variables.
- Validate and limit request sizes, uploads, chat messages and connection rates.
- Do not expose the server publicly until security review and backup/restore tests pass.
- .NET 8 end-of-support must be reviewed before production/public release.

## 7. First sprint tasks

1. Capture remaining Windows toolchain versions: Windows edition/build, MSBuild, NuGet and Node/npm. .NET 8 SDK/runtime and MariaDB 10.11.16 / port 3306 have been verified.
2. Produce the dependency/source-usage matrix for all main-project references.
3. Identify whether `Spike.Runtime.dll` is actually used and determine its legitimate origin if required.
4. [x] Add side-by-side SDK-style `pepperspray/pepperspray.net8.csproj` targeting `net8.0-windows` x64, with PackageReferences and conditional local game DLL references. The legacy csproj remains unchanged.
5. [x] Windows CI and owner-local restore/build passed: server build 42 warnings / 0 errors; adapter harness build 0 warnings / 0 errors.
6. [x] Owner ran the updated 47-assertion MariaDB harness locally; all checks passed, including concurrent-write serialization.
7. [x] Run the isolated .NET 8 MySqlConnector 2.6.2/Dapper smoke test against `pepperspray_dev`; owner output confirms connection, seven-table discovery, Dapper INSERT/SELECT and BIGINT tick round-trip.
8. [x] Run `tools/Pepperspray.DatabaseAdapterTest`: 43 legacy CRUD assertions passed across seven connection-local temporary tables.
9. [x] Add and verify the MariaDB service boundary: `Read`, materialized `IEnumerable`, and `Write` lifecycle probes passed.
10. [x] Expanded integration harness owner result: 47 PASS (4 service lifecycle/concurrency checks + 43 CRUD assertions).
11. [x] Add side-by-side SDK-style `net8.0-windows` x64 project and pin SDK 8.0.428 with root `global.json`.
12. [x] Windows CI and owner-local restore/build pass for both server and adapter harness. Next: inspect startup configuration, confirm all listeners bind to loopback, and perform the first controlled server start.

## 8. Definition of done

Do not mark migration work complete until the corresponding evidence exists:

- project restore: clean `dotnet restore` output;
- build: clean `dotnet build` output on Windows;
- database: successful connection and integration tests against MariaDB;
- migration: row counts and sample records validated;
- runtime: process starts and health checks pass;
- compatibility: test account, character, room and chat flow passes;
- security: no secrets in logs and backup/restore procedure tested.
