# Pepperspray — Test Results Log

Record every build, startup, protocol, database and feature test here. Do not mark a test as passed without evidence.

## Test report template

### YYYY-MM-DD — Test name

- **Branch/commit:**
- **Machine:** Windows edition/build, CPU, RAM
- **Toolchain:** .NET SDK, MSBuild, NuGet, Node/npm, MariaDB
- **Component:**
- **Test type:** static / restore / build / startup / integration / load / security
- **Preconditions:**
- **Steps:**
  1.
  2.
  3.
- **Expected result:**
- **Actual result:**
- **Result:** NOT RUN / PASS / FAIL / BLOCKED
- **Logs/artifacts:** link or local path; secrets must be redacted
- **Related issue/PR:**
- **Follow-up:**

---

## Initial baseline

### 2026-12-14 — Repository source inspection

- **Branch/commit:** `master` / `e6afef4a49666d6c45630d3844a96dbb2328d414`
- **Machine:** GitHub source inspection; no Windows build host used
- **Component:** solution and project manifests
- **Test type:** static
- **Expected result:** identify project layout and declared build dependencies
- **Actual result:** three projects identified; main server targets .NET Framework 4.6.1, plugin targets .NET Framework 4.0, proxy manifest declares Express/Socket.IO/Winston
- **Result:** PASS for static inventory only
- **Limitations:** no compilation, server startup, MariaDB connection or client connection was performed

### 2026-12-14 — Windows recovery CI validation

- **Branch/commit:** `recovery/phase-0-foundation` / `3bf7502b1fb0e134288b4822d31a9481aed59c0c`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** GitHub Actions Windows runner; Node.js 20
- **Component:** PowerShell recovery scripts, runtime XML initializer, Socket.IO proxy entry point
- **Test type:** syntax / configuration validation
- **Expected result:** PowerShell scripts parse; initializer creates a valid local-only config and database directory; proxy JavaScript parses
- **Actual result:** all workflow steps completed successfully
- **Result:** PASS
- **Logs/artifacts:** [GitHub Actions run #7](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49284514519)
- **Limitations:** no legacy .NET build, database file creation, server startup or client connection was tested

### 2026-12-14 — Windows CI security-log regression checks

- **Branch/commit:** `recovery/phase-0-foundation` / `2ef8ee411c4076174b09d1b3a05a3c8481b5272b`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** PowerShell, Node.js 20
- **Component:** LoginService and Socket.IO proxy logging
- **Test type:** static security regression check
- **Actual result:** targeted checks completed successfully
- **Result:** PASS for the targeted static checks only
- **Logs/artifacts:** [GitHub Actions run #15](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49285130712)
- **Limitations:** not a full security audit or runtime log review

### 2026-12-14 — Windows CI idempotence and Git-ignore checks

- **Branch/commit:** `recovery/phase-0-foundation` / `82ff3669e9ea2aa1a43901ad33ea2ab5bc00c56a`
- **Machine:** GitHub-hosted `windows-latest` runner
- **Toolchain:** PowerShell, Node.js 20, Git
- **Component:** Windows runtime-data initializer and repository ignore rules
- **Test type:** integration / configuration safety
- **Actual result:** initializer preserved the existing config on repeat execution; Git ignored generated runtime data; all workflow steps passed
- **Result:** PASS
- **Logs/artifacts:** [GitHub Actions run #22](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49285535678)
- **Limitations:** no legacy .NET build or server process was started

### 2026-12-14 — Owner Windows 11 preflight and runtime-data initialization

- **Branch/commit:** owner-provided checkout at `C:\3DX`; exact commit not captured
- **Machine:** Owner Windows 11 PowerShell session
- **Component:** recovery preflight and local runtime-data initializer
- **Test type:** environment preflight / configuration initialization
- **Actual result:** both scripts executed. Runtime configuration was created at `C:\3DX\peppersprayData\configuration.xml`; the SQLite database directory was created. Preflight found unresolved references and initially did not discover MSBuild/NuGet in that shell.
- **Result:** PASS for script execution and local config initialization; compilation not tested
- **Logs/artifacts:** user-provided console output in conversation; generated configuration contains a private salt and must not be shared

### 2026-12-14 — Owner toolchain and legacy package restore (reported)

- **Branch/commit:** exact checkout commit not captured
- **Machine:** Owner Windows machine
- **Toolchain:** Visual Studio 2022 Build Tools; NuGet CLI 8.0.1.101; owner also reports .NET 8 SDK x64 and MariaDB installed/working
- **Component:** legacy solution dependency restore
- **Test type:** toolchain / package restore
- **Expected result:** package dependencies restore; legacy project can proceed to compile checks
- **Actual result:** prior console summary reported 38 NuGet packages restored. The legacy .NET Framework 4.6.1 build remained blocked by missing targeting pack/reference assemblies and other external assembly references.
- **Result:** PARTIAL PASS for package restore; legacy build BLOCKED
- **Logs/artifacts:** owner-provided console output summarized in conversation; full output should be retained locally with secrets removed
- **Follow-up:** new development path is the direct SDK-style .NET 8 conversion. This entry does not prove that the .NET 8 project compiles or that MariaDB is connected.

### 2026-12-14 — Architecture decision and migration branch

- **Branch:** `recovery/direct-net8-mariadb`, created from `recovery/phase-0-foundation`
- **Component:** project governance and architecture
- **Test type:** repository branch operation / documentation
- **Expected result:** preserve foundation work and isolate direct .NET 8 + MariaDB modernization
- **Actual result:** branch creation succeeded; roadmap, status and migration documents are being updated
- **Result:** PASS for branch creation only
- **Limitations:** no source project conversion, compilation, MariaDB schema, connection or server startup has been performed


### 2026-12-14 — Owner .NET SDK/runtime inventory

- **Branch/commit:** owner-provided checkout path `C:\\3DX`; active Git branch was not included in the pasted output
- **Machine:** Windows reported by .NET host, OS version `10.0.19045`, RID `win-x64`; Windows edition and exact machine identity not shown
- **Toolchain:** .NET SDKs `8.0.428`, `9.0.315`, `10.0.301`; initially selected SDK `10.0.301`; MSBuild `18.6.4+96856fd72`; .NET 8 runtime `Microsoft.NETCore.App 8.0.34` and `Microsoft.AspNetCore.App 8.0.34`
- **Component:** local Windows .NET toolchain
- **Test type:** environment inventory
- **Expected result:** confirm .NET 8 SDK/runtime availability for the planned `net8.0` build
- **Actual result:** SDK 8.0.428 and runtime 8.0.34 are installed. SDK 10.0.301 was selected by default because the output reports no `global.json` in the current directory hierarchy. The modernization branch now adds a repository-root `global.json` pinning SDK 8.0.428.
- **Result:** PASS for SDK/runtime presence; project restore/build NOT RUN
- **Logs/artifacts:** owner-provided console output in the ChatGPT conversation
- **Follow-up:** from repository root run `dotnet --version` and verify it reports 8.0.428. Confirm the Git branch and working tree. The pasted output did not include MariaDB version/service results or Node/npm versions.
- **Note:** MAUI/iOS/Android/Mac Catalyst workloads are not needed for this server project; no workload restore is required. Earlier notes describe Windows 11, while this output reports OS version 10.0.19045; confirm the actual Windows edition/build.



### 2026-12-14 — Owner clarification: database runs through XAMPP

- **Branch/commit:** owner-provided checkout; active branch not independently confirmed in this message
- **Machine:** Owner Windows environment
- **Component:** XAMPP database service (Control Panel module is labelled "MySQL")
- **Test type:** environment clarification
- **Expected result:** identify the available local database server for the MariaDB migration
- **Actual result:** owner reports that the MySQL service through XAMPP is working. Apache Friends documents that XAMPP has shipped MariaDB instead of Oracle MySQL since XAMPP 5.5.30 / 5.6.14; the Control Panel continues to label the module "MySQL". Exact server engine/version, port and SQL connection result have not yet been captured.
- **Result:** PARTIAL — local XAMPP database is reported working; exact MariaDB version and connection details NOT VERIFIED
- **Follow-up:** run `SELECT VERSION() AS server_version, @@version_comment AS server_flavor, @@port AS server_port;` in phpMyAdmin's SQL tab. Do not share passwords or connection secrets.
- **Reference:** https://www.apachefriends.org/faq_windows


### 2026-12-14 — Owner XAMPP MariaDB version query

- **Branch/commit:** owner-provided checkout at `C:\\3DX`; active branch not independently confirmed in the pasted output
- **Machine:** Owner Windows environment; XAMPP local database service
- **Toolchain:** XAMPP MariaDB command-line client; exact client version not separately recorded
- **Component:** XAMPP SQL server
- **Test type:** database connectivity / server identification
- **Preconditions:** XAMPP database service running; local CLI connection to `127.0.0.1:3306`
- **Steps:** executed a SQL query returning `VERSION()`, `@@version_comment` and `@@port`
- **Expected result:** identify server engine, exact version and listening port
- **Actual result:** `10.11.16-MariaDB`, `MariaDB Server`, port `3306`; query returned one row successfully
- **Result:** PASS for local CLI query and server identification
- **Limitations:** does not yet prove that the Pepperspray .NET process can connect; no schema or application database has been created by this test
- **Follow-up:** create a dedicated local development database and least-privilege application user; then test a .NET 8 connection using MySqlConnector. Do not use the MariaDB root account in the server configuration and do not commit credentials.


### 2026-12-14 — Created dedicated Pepperspray development database

- **Branch/commit:** owner-provided PowerShell/MariaDB CLI session; active Git branch not included in the pasted output
- **Machine:** Owner Windows environment; XAMPP MariaDB 10.11.16 on TCP port 3306
- **Component:** MariaDB database provisioning
- **Test type:** database DDL / permissions
- **Preconditions:** connected to MariaDB as `LifeGold`
- **Steps:** executed `CREATE DATABASE IF NOT EXISTS pepperspray_dev CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;`
- **Expected result:** create the isolated `pepperspray_dev` database using utf8mb4
- **Actual result:** MariaDB returned `Query OK, 1 row affected`
- **Result:** PASS for database creation
- **Limitations:** this confirms the account can create the database. It does not yet prove the .NET server can connect or that table creation, CRUD, transactions and migrations work.
- **Follow-up:** verify `SELECT DATABASE();`, `SHOW GRANTS;`, and a temporary table create/drop inside `pepperspray_dev`. Keep credentials out of Git and logs.


### 2026-12-14 — LifeGold database table DDL permissions

- **Branch/commit:** owner-provided MariaDB CLI session; active Git branch not included in the pasted output
- **Machine:** Owner Windows environment; XAMPP MariaDB 10.11.16 on TCP port 3306
- **Component:** MariaDB privileges in `pepperspray_dev`
- **Test type:** database DDL / permissions
- **Preconditions:** connected as `LifeGold`; selected `pepperspray_dev`
- **Steps:** created temporary table `__pepperspray_permission_check` with integer primary key, then dropped it
- **Expected result:** account can create and drop tables in the dedicated development database
- **Actual result:** both statements returned `Query OK`
- **Result:** PASS for CREATE TABLE and DROP TABLE permissions
- **Limitations:** does not establish least-privilege scope; full `SHOW GRANTS` was not provided. Does not test application connection or CRUD.
- **Follow-up:** apply the reviewed seven-table schema migration, then verify tables and index definitions.


### 2026-12-14 — Owner verified seven MariaDB application tables

- **Branch/commit:** owner-provided MariaDB CLI session; active Git branch not included in the pasted output
- **Machine:** Owner Windows environment; XAMPP MariaDB 10.11.16 on TCP port 3306
- **Component:** `pepperspray_dev` initial schema
- **Test type:** database schema verification
- **Preconditions:** connected as `LifeGold` and selected `pepperspray_dev`; initial schema migration had been submitted
- **Steps:** executed `SHOW TABLES;`
- **Expected result:** all seven legacy application tables are present
- **Actual result:** MariaDB returned seven rows: `blacklistrecord`, `character`, `friendliaison`, `gift`, `offlinemessage`, `photoslot`, `user`
- **Result:** PASS for presence of all seven tables
- **Limitations:** this does not verify each column, index, collation, CRUD behavior, .NET connectivity or server integration
- **Follow-up:** run the .NET 8 smoke test in `tools/Pepperspray.DatabaseSmokeTest`.


### 2026-12-14 — First .NET 8 MariaDB smoke-test attempt

- **Branch/commit:** owner-provided Windows PowerShell session; exact local HEAD not included in the pasted output
- **Machine:** Windows x64; .NET SDK 8.0.428 selected successfully
- **Component:** `tools/Pepperspray.DatabaseSmokeTest`
- **Test type:** .NET package restore and MariaDB connection smoke test
- **Expected result:** open a .NET 8 connection to XAMPP MariaDB and verify seven tables plus isolated Dapper round-trip
- **Actual result:** NuGet restore emitted NU1902 for MySqlConnector 2.4.0 / GHSA-473q-m89c-ghf8. Program then reported `PEPPERSPRAY_DB_PASSWORD` missing and returned exit code 2 before opening a database connection.
- **Result:** FAIL / BLOCKED before connection; no database failure established
- **Follow-up:** smoke test updated to prompt for password directly with hidden console input; MySqlConnector bumped to 2.6.2, which is above the advisory's patched minimum 2.6.1. Rerun after pulling latest branch.
- **Security note:** GHSA-473q-m89c-ghf8 concerns password disclosure in a specific zero-configuration TLS configuration using VerifyCA/VerifyFull without a configured CA. Local loopback was not the attack scenario in the advisory, but the dependency should still be updated. For future remote hosting, configure CA-validated TLS and keep the provider patched.
- **Evidence:** owner-provided console output in this conversation.



### 2026-12-14 — .NET 8 to XAMPP MariaDB smoke test PASS

- **Branch:** `recovery/direct-net8-mariadb`
- **Machine:** Owner Windows x64 environment; .NET SDK 8.0.428
- **Database:** XAMPP MariaDB Server 10.11.16 at `127.0.0.1:3306`; database `pepperspray_dev`; account `LifeGold`
- **Component:** `tools/Pepperspray.DatabaseSmokeTest`
- **Test type:** provider connectivity, schema discovery and isolated Dapper round-trip
- **Steps:** ran the .NET 8 smoke-test console program; entered password at hidden interactive prompt
- **Actual output:**
  - `Connected: MariaDB Server 10.11.16-MariaDB`
  - `Endpoint: 127.0.0.1:3306; database: pepperspray_dev`
  - `Schema check: PASS (7 legacy tables found).`
  - `Dapper INSERT/SELECT and BIGINT .NET-tick round-trip: PASS.`
  - `RESULT: PASS`
- **Result:** PASS for the isolated .NET 8 + MySqlConnector + Dapper integration test
- **Limitations:** does not yet prove that the main Pepperspray server project builds, that its existing Database service uses MariaDB, or that all seven legacy CRUD method groups work against the new provider.
- **Follow-up:** preserve the existing `DatabaseConnection` method contract and convert the main server project to SDK-style `net8.0` before switching the runtime database implementation.
- **Security:** MySqlConnector dependency in the smoke-test project is 2.6.2; password was entered interactively and was not included in the repository or pasted output.


### 2026-12-14 — Initial MariaDB adapter and isolated CRUD harness added

- **Branch:** `recovery/direct-net8-mariadb`
- **Files:** `pepperspray/SharedServices/Database.MariaDb.cs`, `tools/Pepperspray.DatabaseAdapterTest/`
- **Implementation:** added a MariaDB/Dapper implementation for the original database operations across Character, User, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord. Existing operation names and not-found semantics are retained; query results are materialized before returning to avoid deferred enumeration on pooled connections.
- **Date compatibility:** a Dapper type handler maps legacy DateTime values to/from BIGINT .NET ticks and recreates DateTime with Unspecified kind, matching the original tick-only SQLite representation.
- **Safety of test harness:** it creates seven connection-local TEMPORARY TABLEs with the same names as the production tables. Those temporary tables shadow permanent tables only on the test connection; adapter CRUD assertions therefore do not alter permanent application rows.
- **Coverage authored:** insert/update/delete/find/list/count operations and blacklist/friend query semantics across the seven model groups.
- **Result:** implementation and test harness committed; compilation and execution NOT YET RUN. Do not treat adapter as integrated or verified.
- **Next:** owner runs `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`; fix any compiler/runtime issues; then convert the main server project and wire the tested adapter.


### 2026-12-14 — MariaDB adapter test reached DateTime tick mismatch

- **Branch:** `recovery/direct-net8-mariadb`
- **Machine:** Owner Windows PowerShell; .NET 8 SDK 8.0.428; XAMPP MariaDB 10.11.16
- **Component:** `tools/Pepperspray.DatabaseAdapterTest` and `pepperspray/SharedServices/Database.MariaDb.cs`
- **Test type:** integration
- **Actual output:** compilation completed with CS8618 nullable-reference warnings in test POCOs; MariaDB password prompt succeeded; UserInsert, UserFind(username), UserFind(id), UserFindByToken passed; assertion `User DateTime tick read` failed.
- **Result:** FAIL at exact LastSeenAt tick comparison; database connectivity and preceding User operations passed. No evidence that later CRUD assertions ran.
- **Root cause status:** implicit global Dapper DateTime type-handler conversion was not reliable in this integration path. Exact stored/raw value was not yet separately printed, so the precise low-level behavior remains unconfirmed.
- **Correction committed:** removed the implicit global DateTime handler. User/Character/Gift writes now pass explicit `.Ticks` BIGINT parameters; reads project BIGINT columns into `long` DTO properties and explicitly construct `DateTime(ticks, DateTimeKind.Unspecified)`. Extended assertions cover User LastSeenAt and CreatedAt read/update and Kind compatibility. CS8618 warnings in adapter/test POCO strings were suppressed with null-forgiving initializers without changing runtime data.
- **Commit:** adapter/test changes are on `recovery/direct-net8-mariadb`; see latest branch files.
- **Result after correction:** NOT RUN — awaiting owner rerun.
- **Follow-up:** pull latest branch and rerun `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`.


### 2026-12-14 — .NET 8 MariaDB legacy adapter integration test PASS (43 assertions)

- **Branch:** `recovery/direct-net8-mariadb`
- **Machine:** Owner Windows PowerShell; .NET SDK 8.0.428; XAMPP MariaDB Server 10.11.16 at `127.0.0.1:3306`; database `pepperspray_dev`; account `LifeGold`
- **Component:** `tools/Pepperspray.DatabaseAdapterTest` and `pepperspray/SharedServices/Database.MariaDb.cs`
- **Test type:** integration / legacy CRUD compatibility
- **Steps:** ran `dotnet clean .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`, then `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`; supplied password through hidden prompt.
- **Clean result:** BUILD SUCCEEDED; 0 warnings; 0 errors.
- **Actual test result:** all 43 assertions printed PASS, followed by:
  `RESULT: PASS — MariaDbDatabaseConnection passed legacy CRUD checks against seven connection-local temporary tables.`
- **Coverage:** User insert/find by username/id/token/update and LastSeenAt/CreatedAt BIGINT tick round-trip plus DateTime Kind; Character insert/find variants/list/update and LastLogin ticks; PhotoSlot insert/get/find/list/update/delete; FriendLiaison insert/find in both participant orders/delete; Gift insert/find/count/paging/delete and Date ticks; OfflineMessage insert/find/delete; BlacklistRecord insert/find/list/delete.
- **Data safety:** the harness creates connection-local MariaDB TEMPORARY TABLEs which shadow same-named permanent tables only on the test connection. These assertions did not operate on permanent application rows.
- **Result:** PASS for the isolated adapter CRUD compatibility test.
- **Limitations:** this does not prove that the main Pepperspray server project builds, that its DI/service layer uses the adapter, that a server process starts, or that a game client can authenticate/connect.
- **Follow-up:** inspect the legacy Database service contract and DI construction path; convert the main server project to SDK-style `net8.0`, wire MariaDB behind the existing service boundary, then build and test server startup in loopback-only mode.


### 2026-12-14 — MariaDB Database service wrapper added (verification pending)

- Added `pepperspray/SharedServices/Database.MariaDb.Service.cs`.
- Preserves the existing `Database.Read` / `Database.Write` callback pattern used by feature services, with the callback parameter inferred as `MariaDbDatabaseConnection`.
- Opens one adapter connection per callback and disposes it at callback completion; MySqlConnector provider pooling is enabled.
- Reads host, port, schema, user and password from `PEPPERSPRAY_DB_*` process environment variables. Schema, user and password are mandatory; no credential is stored in source.
- Extended `tools/Pepperspray.DatabaseAdapterTest` to compile the wrapper and perform read-only `Gift` count probes through both `Read` and `Write`, before running the existing seven-table temporary-table CRUD suite.
- The two wrapper probes and the updated harness have **not** yet been executed by the owner. No build or runtime success is claimed.
- Integration constraint: the legacy old-style main csproj still compiles `SharedServices/Database.cs` (SQLite). The SDK-style .NET 8 conversion must exclude that file and include `Database.MariaDb.Service.cs` and `Database.MariaDb.cs`.
- Next: owner runs the updated harness; then convert the main project and perform the first Windows restore/build.

### 2026-12-14 — MariaDB service lifecycle + legacy CRUD integration PASS (46 assertions)

- **Branch:** `recovery/direct-net8-mariadb`
- **Machine:** Owner Windows PowerShell; .NET 8 SDK 8.0.428 available; XAMPP MariaDB 10.11.16 at `127.0.0.1:3306`; schema `pepperspray_dev`; account `LifeGold`
- **Component:** `tools/Pepperspray.DatabaseAdapterTest`, `Database.MariaDb.Service.cs`, `Database.MariaDb.cs`
- **Test type:** integration / service lifecycle / legacy CRUD compatibility
- **Command:** `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`
- **Credential handling:** owner supplied `PEPPERSPRAY_DB_PASSWORD` through a hidden PowerShell `Read-Host -AsSecureString` flow; no password was included in the transcript or source.
- **Service lifecycle probes (3):** `Database.Read`, materialized `IEnumerable` after connection disposal, and `Database.Write` — all PASS.
- **Legacy CRUD assertions (43):** User, Character, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord — all PASS, including BIGINT DateTime tick read/update and DateTime Kind compatibility.
- **Actual result:** 46 individual PASS lines and final `RESULT: PASS` summary.
- **Data safety:** service probes are read-only; CRUD assertions use seven connection-local MariaDB TEMPORARY TABLEs which shadow permanent tables only on the test connection.
- **Result:** PASS for the MariaDB adapter and `Database` service boundary test.
- **Limitations:** the main server project has not yet been restored or built; this does not prove process startup, DI runtime behaviour, login, room/chat compatibility or client connection.
- **Follow-up:** restore/build the new side-by-side SDK-style project `pepperspray/pepperspray.net8.csproj` on Windows.
### 2026-12-14 — Windows CI build of SDK-style .NET 8 server and adapter harness

- **Branch/commit:** `recovery/direct-net8-mariadb` / `6ff0c54e71c0daef72af4fd6c2767ba10e2aeb46`
- **Machine:** GitHub-hosted Windows runner
- **Toolchain:** .NET SDK 8.0.428 selected by root `global.json`
- **Component:** `pepperspray/pepperspray.net8.csproj` (`net8.0-windows`, x64) and `tools/Pepperspray.DatabaseAdapterTest`
- **Test type:** restore / build
- **Steps:** `dotnet restore` and `dotnet build` for the server project; `dotnet build` for the MariaDB adapter integration harness.
- **Actual result:** restore succeeded; server build succeeded with 42 warnings and 0 errors; adapter harness build succeeded with 0 warnings and 0 errors.
- **Warnings:** remaining warnings are legacy source quality/analyzer items (notably `CA2200` rethrow patterns, duplicate using directives, unused/unreachable code, and SQLite package RID metadata). The earlier NU1904 IpMatcher and NU1903 Newtonsoft.Json audit warnings disappeared after upgrading those package references.
- **Result:** PASS for Windows CI restore/build. This is not a local build on the owner's machine and does not prove server startup or client compatibility.
- **Follow-up:** owner pulls latest branch, runs local restore/build, then executes the updated MariaDB adapter harness. A new concurrency assertion has been added after the previously owner-verified 46-check run; the updated total is 47 and needs a fresh owner-run result.
### 2026-12-14 — Owner-local .NET 8 build and MariaDB adapter suite PASS (47 assertions)

- **Branch:** `recovery/direct-net8-mariadb`
- **Machine:** Owner Windows PowerShell, local `C:\3DX` checkout
- **Toolchain:** .NET SDK 8.0.428; target output `net8.0-windows`
- **Restore command:** `dotnet restore .\pepperspray\pepperspray.net8.csproj`
- **Restore result:** succeeded.
- **Server build command:** `dotnet build .\pepperspray\pepperspray.net8.csproj --no-restore --configuration Debug`
- **Server build result:** `pepperspray.dll` emitted to `pepperspray\bin\Debug\net8.0-windows`; build succeeded with 42 warnings and 0 errors.
- **Warnings observed:** duplicate using directives (CS0105), lowercase type name (CS8981), unused variable/field (CS0168/CS0169), unreachable code (CS0162), uninitialized field (CS0649), stack-trace-losing rethrows (CA2200), and SQLite native runtime identifier warning (NETSDK1206). These are warnings, not build failures; several should be triaged before release.
- **MariaDB test command:** `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`
- **Actual result:** 47 PASS lines and final `RESULT: PASS`.
- **Service checks (4):** pooled `Database.Read` lifecycle; materialized `IEnumerable` lifetime; `Database.Write` callback lifecycle; concurrent mutating `Database.Write` callbacks serialized to preserve legacy `ReaderWriterLockSlim` semantics.
- **Legacy CRUD checks (43):** User, Character, PhotoSlot, Liaison, Gift, OfflineMessage and Blacklist operations, including BIGINT DateTime ticks and DateTime Kind compatibility.
- **Data safety:** CRUD checks use seven MariaDB connection-local TEMPORARY TABLEs; permanent application tables were not changed.
- **Credential handling:** password entry was hidden in the PowerShell/console prompts; no password appears in the supplied log.
- **Result:** PASS for owner-local restore/build and the 47-assertion MariaDB adapter/service suite.
- **Limitations:** the main server executable has not yet been started. This does not yet verify DI initialization, REST/Chat listeners, login, room/chat protocol, or game-client connectivity.
- **Next:** review server startup configuration and binding addresses; launch only in loopback-only mode after verifying no public listener is enabled.

### 2026-12-14 — Gameplay/runtime reliability follow-up: Windows CI PASS

- **Branch:** `feature/chat-runtime-reliability` (draft PR #3)
- **Commit tested:** `5e1d62675a93779ecc5e81e2d3d08831acbe9d3b`
- **Runner:** GitHub-hosted Windows runner
- **Workflow:** [Pepperspray .NET 8 server build — run 49364430425](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49364430425)
- **Test type:** PowerShell syntax validation, .NET restore/build, adapter harness build.
- **Steps and actual results:**
  - PowerShell syntax validation across `recovery/scripts/*.ps1`: **PASS**.
  - `dotnet restore .\\pepperspray\\pepperspray.net8.csproj`: **PASS**.
  - `dotnet build .\\pepperspray\\pepperspray.net8.csproj --no-restore --configuration Debug`: **PASS**.
  - `dotnet build .\\tools\\Pepperspray.DatabaseAdapterTest\\Pepperspray.DatabaseAdapterTest.csproj --configuration Debug`: **PASS**.
- **Changes covered by this build:** MariaDB write transactions; room ownership/duplicate/stale-close protections; atomic slowmode; expulsion-record locking; unique/idempotent group membership; synchronized world player removal; login session cleanup and awaited broadcasts; loopback runtime smoke-test script.
- **Runtime status:** the new `Test-PeppersprayLocal.ps1` was syntax-checked, not executed against a running server. No MariaDB runtime test or game-client login/room/chat compatibility test was performed by this CI run.
- **Result:** **PASS for Windows CI build and PowerShell syntax.** Server startup and end-to-end multiplayer compatibility remain unverified.

### 2026-12-14 — Login/chat payload redaction and latest Windows CI PASS

- **Branch:** `feature/chat-runtime-reliability` (draft PR #3)
- **Commit tested:** `e8a9b72fdda43024d2a06c4d55469e5c76aaf6ba`
- **Runner:** GitHub-hosted Windows runner
- **Workflow:** [Pepperspray .NET 8 server build — run 49365818266](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49365818266)
- **Security changes:** login request logs now record command name and argument count rather than raw request JSON; session tokens are omitted from disconnect logs; outbound login response logs record byte count rather than JSON; chat protocol debug descriptions report payload type/count rather than message contents.
- **Session lifecycle changes:** initial login and reconnect associate the session token with the client object; disconnected clients are removed only if they are still the active connection for that token; login broadcasts collect and await each send promise.
- **CI checks and actual results:**
  - PowerShell script syntax validation: **PASS**.
  - Static checks against raw login request, session token, password-hash and chat payload logs: **PASS**.
  - .NET 8 server restore/build: **PASS**.
  - MariaDB adapter harness build: **PASS**.
- **Intermediate build correction:** an earlier CI attempt caught CS0841 because the redacted client log referenced the outbound byte buffer before its declaration. The final implementation uses `Encoding.UTF8.GetByteCount(str)`; the final run above passed.
- **Runtime status:** CI did not start the server, connect to MariaDB, or authenticate a game client. The loopback smoke-test script was syntax-checked only.
- **Result:** **PASS for Windows CI build and static secret-log checks.** End-to-end login, room, chat and client compatibility remain unverified.

### 2026-12-14 — Protocol payload redaction regression harness: Windows CI PASS

- **Branch:** `feature/chat-runtime-reliability` (draft PR #3)
- **Commit tested:** `c35fc0cb7212214dbc783cdc2faba39919157ce1`
- **Runner:** GitHub-hosted Windows runner
- **Workflow:** [Pepperspray .NET 8 server build — run 49366756541](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49366756541)
- **Harness:** `tools/Pepperspray.ProtocolTest`, compiling the production `ChatServer/Protocol/Message.cs` source directly.
- **Assertions:** 7 PASS — login payload shape retained; session token/password hash redacted; private-message payload shape retained; private message body redacted; dictionary shape retained; dictionary token value redacted; ping debug description unchanged.
- **Full workflow:** PowerShell syntax, static authentication/chat log checks, .NET 8 server restore/build, MariaDB adapter harness build and protocol redaction test execution all **PASS**.
- **Limitations:** the protocol harness tests debug-description redaction only. It does not open sockets, connect to MariaDB, authenticate a game client or validate live room/chat behaviour.
- **Result:** **PASS for the Windows CI build and 7 protocol logging regression assertions.**


---

### 2026-12-14 — Windows CI on current PR HEAD (run #76)

- **Branch/commit:** `feature/chat-runtime-reliability` / `b1543c6b392552f30f74019674797680e8ebaf65`
- **Machine:** GitHub-hosted Windows runner
- **Component:** .NET 8 server project, MariaDB adapter test harness, PowerShell launch/test scripts, targeted authentication/chat log guards, protocol redaction harness
- **Test type:** Windows CI / restore / build / static security regression / protocol logging regression
- **Expected result:** PowerShell scripts parse; targeted log guards pass; .NET 8 server and adapter harness restore/build; seven redaction assertions pass.
- **Actual result:** workflow run `49367638647` (#76) completed with conclusion **success**. The single `build-server` job and all listed steps passed: SDK setup, PowerShell syntax, auth/chat log leak checks, .NET 8 restore/build, MariaDB adapter harness build and protocol redaction tests.
- **Result:** **PASS for CI build and targeted static/protocol-redaction checks only.**
- **Logs/artifacts:** [GitHub Actions run #76](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49367638647)
- **Limitations:** this run does not launch the server, connect the server process to MariaDB, validate live CRUD/restart persistence, authenticate a user, open two client sessions, or test room/group/chat events. It therefore does not establish runtime or game-client compatibility.
- **Follow-up:** Sprint 3 is the first private Windows runtime gate: server start, MariaDB process connection, loopback listener/health checks, then two-client legacy protocol tests.


---

### 2026-12-14 — Owner Windows MariaDB adapter integration rerun

- **Branch/commit:** owner PowerShell session at `C:\\3DX`; exact Git branch and commit SHA not included in the submitted output.
- **Machine:** owner Windows machine; PowerShell prompt `PS C:\\3DX>`.
- **Component:** `tools/Pepperspray.DatabaseAdapterTest`, MariaDB-backed `Database` service and legacy CRUD adapter.
- **Test type:** live MariaDB integration / persistence adapter / lifecycle and concurrency.
- **Command:** `dotnet run --project .\\tools\\Pepperspray.DatabaseAdapterTest\\Pepperspray.DatabaseAdapterTest.csproj`.
- **Expected result:** four Database.Read/Write lifecycle and serialization probes plus 43 legacy CRUD assertions pass against seven connection-local temporary tables.
- **Actual result:** owner-provided console output reports every assertion PASS and final `RESULT: PASS`. Covered pooled connection lifecycle/materialization, serialized writes, generated IDs, lookup/update/delete operations for User, Character, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord, and BIGINT tick/DateTime compatibility.
- **Result:** **PASS — 47/47 adapter assertions on the owner's Windows machine against MariaDB.**
- **Limitations:** the harness uses connection-local temporary tables. This confirms .NET-to-MariaDB connectivity and adapter behaviour, but not the main server process startup, CRUD against the permanent application tables, restart persistence, login, room/group/chat traffic or client compatibility.
- **Follow-up:** run the read-only Windows preflight and proceed to first server startup. The first `Invoke-Preflight.ps1` attempt was blocked by the machine's PowerShell Execution Policy (`PSSecurityException`); this is an execution-policy restriction, not a Pepperspray test failure. Use a process-scoped policy bypass for this one PowerShell session only; do not change LocalMachine or CurrentUser policy.
- **Evidence:** user-provided PowerShell output in the project conversation; no credentials included.


---

### 2026-12-14 — First owner Windows .NET 8 server startup

- **Machine/working directory:** owner Windows machine, `C:\\3DX`.
- **Build output:** `C:\\3DX\\pepperspray\\bin\\Debug\\net8.0-windows\\pepperspray.dll`.
- **Command:** `.\recovery\scripts\Start-Pepperspray.ps1 -Configuration Debug`.
- **Observed startup:** process logged `pepperspray v1.4_rc2`; ChatManager initialized; permanent rooms loaded (0); watchdog threads started; CoreServer bound and listened on `127.0.0.1:8081`; REST API bound and listened on `127.0.0.1:8080`; WorldStorage initialized with capacity 32; CORS allow-address set to `http://127.0.0.1`; LoginServer bound and listened on `127.0.0.1:8082`.
- **Result:** **PASS — main .NET 8 process startup and all three loopback listener binds confirmed by owner-provided console output.**
- **Observed messages:** subsequent `Unknown REST request on /` debug messages appeared. These are requests to the root path and do not establish a health-check failure; the smoke test checks `/health`.
- **Not yet verified:** REST health response, independent TCP reachability from a second shell, server-process MariaDB connection/CRUD, login, room/group/chat protocol, Socket.IO proxy or game-client compatibility.
- **Evidence limitation:** local Git branch and exact source commit SHA were not included in the submitted console output. Do not associate this runtime result with a particular repository commit until verified locally.
- **Next gate:** keep the server process running and execute `.\recovery\scripts\Test-PeppersprayLocal.ps1` from a second PowerShell window. Then verify MariaDB access from the running server process before attempting client authentication.


---

### 2026-12-14 — Owner Windows loopback smoke test

- **Machine/working directory:** owner Windows machine, `C:\\3DX`; server remained running in the first PowerShell window.
- **Test command:** `.\recovery\scripts\Test-PeppersprayLocal.ps1` from a second PowerShell window after a process-scoped ExecutionPolicy bypass.
- **Local script repair:** the local script tail had encoding damage that caused a PowerShell parser error. The owner repaired the final output lines using UTF-8 with BOM; the parser then reported zero syntax errors. The test ran successfully.
- **Actual result:** Chat TCP `127.0.0.1:8081` PASS; Login TCP `127.0.0.1:8082` PASS; REST `http://127.0.0.1:8080/health` PASS (HTTP 200 and body `ok`). Final message: all three loopback listeners reachable.
- **Result:** **PASS — 3/3 loopback listener/health checks.**
- **Limitations:** TCP reachability and REST health do not test authentication or the game protocol. They do not prove the main server process has opened a MariaDB connection: database service injection builds a connection string, while a connection is opened when an application DB operation runs. The separate adapter harness result remains distinct.
- **Not tested:** permanent application schema/tables, server-process DB CRUD, restart persistence, login, room/group/chat events, Socket.IO proxy and game-client compatibility.
- **Next gate:** verify the actual application schema and perform a safe server-process database read using a controlled login/test account. Do not enable public binding or alter legacy wire message names/payloads.

---

### 2026-12-14 — Owner Windows permanent-schema MariaDB smoke test

- **Machine/working directory:** owner Windows machine, PowerShell prompt `PS C:\\3DX>`.
- **Command:** `dotnet run --project .\\tools\\Pepperspray.DatabaseSmokeTest\\Pepperspray.DatabaseSmokeTest.csproj`.
- **Database:** MariaDB Server 10.11.16 at `127.0.0.1:3306`, database `pepperspray_dev`; password requested through the test's hidden console input.
- **Expected result:** connect to MariaDB, find all seven permanent legacy tables, and complete an isolated Dapper INSERT/SELECT plus BIGINT .NET-tick round-trip.
- **Actual result:** owner output reports `Connected: MariaDB Server 10.11.16`; `Schema check: PASS (7 legacy tables found)`; `Dapper INSERT/SELECT and BIGINT .NET-tick round-trip: PASS`; final `RESULT: PASS`.
- **Result:** **PASS — MariaDB connectivity, permanent legacy schema discovery and isolated Dapper round-trip.**
- **Limitations:** this is a standalone smoke-test process using its own connection and isolated round-trip. It does not prove that the already-running main Pepperspray server has performed a DB operation, nor does it test login, restart persistence, game protocol or client compatibility.
- **Next gate:** diagnose the observed ChatServer serialization failure (UnityEngine, Version=1.0.0.0 assembly load) using the legitimate UnityEngine assembly from the authorized game/runtime installation. Then verify DB CRUD through a controlled main-server application operation; retain loopback-only listeners and legacy binary protocol.
- **Evidence:** owner-provided PowerShell output in the project conversation; no credentials included.

---

### 2026-12-14 — UnityEngine assembly identity diagnostic

- **Owner evidence:** source and runtime `UnityEngine.dll` both exist; each is 614,912 bytes. `ThreeDXChat.Networking.dll` exists in source and runtime; each is 89,600 bytes.
- **Identity:** `ThreeDXChat.Networking.dll.GetReferencedAssemblies()` reports `UnityEngine, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null`.
- **Runtime file identity:** `AssemblyName.GetAssemblyName(UnityEngine.dll)` reports `UnityEngine, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null`.
- **Dependency manifest:** `pepperspray.deps.json` lists `ThreeDXChat.Networking` as `1.0.0.0` and `UnityEngine` as `0.0.0.0`.
- **File identity check:** source and runtime UnityEngine SHA256 hashes match: `CCFAF2E989D71DC91BAD57819C62AE06D8BE7B4FDA3A8336DE2BB70BAF02586B`.
- **Conclusion:** missing-file/copy failure is ruled out. There is a confirmed assembly identity/version mismatch between the Networking reference and deployed UnityEngine binary. This is the leading explanation for the earlier load failure, but a controlled .NET 8 load/serialization reproduction is still required before selecting a fix.
- **Next action:** establish whether `pepperspray/dlls/UnityEngine.dll` is from an authorized installed game client or another source; compare with any legitimate original copy. Do not edit `.deps.json`, patch DLL metadata, or substitute binaries until provenance and compatibility are established.
- **Protocol constraint:** preserve `ThreeDXChat.Networking`, legacy binary serialization, message names and payload shape.

---

### 2026-12-14 — Repository provenance check for legacy binaries

- Git tree confirms both `pepperspray/dlls/UnityEngine.dll` and `pepperspray/dlls/ThreeDXChat.Networking.dll` are tracked repository files, not build outputs created by the recent local runtime session.
- GitHub path history shows both files were already present in commit `c4378f6a8dd8849a95392743a719b974b6f4cead` dated 2019-09-01 (commit message: project file and compilation improvements).
- This establishes that the current branch inherits the binaries from repository history; it does not establish where the original contributor obtained or licensed them. Do not describe them as verified copies from the owner's installed 3DXChat client.
- Owner's local SHA256 comparison confirms source and runtime UnityEngine files are byte-identical. Their assembly identity remains `0.0.0.0`, while Networking requests `1.0.0.0`.
- Next: inspect the local Git history and binary metadata/provenance; compare with an authorized installed-client copy only if the owner can locate one. No binary patch or replacement is authorized by this evidence alone.
---

### 2026-12-14 — Added isolated legacy assembly compatibility experiment (not yet run)

- Added `tools/Pepperspray.LegacyAssemblyTest`, a .NET 8 Windows diagnostic harness that copies the tracked legacy binaries to its output and inspects the actual UnityEngine assembly identity and Networking AssemblyRef.
- The harness first attempts the original binary serialization round-trip in an isolated collectible AssemblyLoadContext. If and only if the baseline fails specifically with FileNotFoundException/FileLoadException, it creates a temporary copy of `ThreeDXChat.Networking.dll` and aligns only its UnityEngine AssemblyRef version to the actual UnityEngine binary version using Mono.Cecil.
- It then attempts to serialize and deserialize a `NodeServerEvent` through the legacy `BinaryExtender` API using the temporary copy. It never writes to or patches either tracked source DLL, and it does not change message names or payload definitions.
- The experiment is diagnostic only. Even a successful round-trip does not establish byte-for-byte compatibility with the official game client; that requires a known-good reference frame or an authorized client test.
- GitHub Actions workflow `net8-server-build.yml` now includes the new test path and invokes the harness on the Windows runner.
- **Status:** committed but NOT RUN yet. Do not treat the assembly mismatch as fixed and do not replace production binaries until the test output is reviewed.
---

### 2026-12-14 — First owner run of legacy assembly harness: harness-side overload ambiguity

- **Command:** `dotnet run --project .\\tools\\Pepperspray.LegacyAssemblyTest\\Pepperspray.LegacyAssemblyTest.csproj` on owner Windows PowerShell.
- **Actual result:** both legacy DLLs were copied to test output; UnityEngine identity reported 0.0.0.0; Networking AssemblyRef reported 1.0.0.0. The baseline probe then stopped with `InvalidOperationException: Sequence contains more than one matching element`.
- **Interpretation:** this is an ambiguity in the diagnostic harness's reflection lookup for legacy serializer methods, not evidence that the assembly binding itself failed. The harness deliberately refused to patch metadata because the exception was not FileNotFoundException/FileLoadException. No production binary was modified.
- **Correction committed:** reflection lookup now enumerates exact-signature candidates, reports available methods if none exist, and deterministically selects a non-generic candidate (then metadata-token order) if duplicate-looking overloads exist. Nullable warning in exception unwrapping also corrected.
- **Result:** harness correction committed; owner rerun and Windows CI result pending. Assembly identity issue remains unresolved.

---

### 2026-12-14 — Legacy serialization round-trip PASS in explicit resolver context

- **Owner command:** `dotnet run --project .\\tools\\Pepperspray.LegacyAssemblyTest\\Pepperspray.LegacyAssemblyTest.csproj`.
- **Actual result:** original, unmodified `UnityEngine.dll` and `ThreeDXChat.Networking.dll` loaded in the harness's custom collectible `LegacyAssemblyLoadContext`; legacy `NodeServerEvent` serialized and deserialized successfully; event name and payload survived the round-trip.
- **Important interpretation:** this harness load context explicitly resolves dependency names to files in the test directory and does not enforce the requested assembly version as the default application resolver would. Therefore this PASS proves the legacy serializer works when UnityEngine is successfully supplied; it does **not** prove that the main server's default .NET 8 assembly resolver can satisfy the Networking reference (1.0.0.0) with the UnityEngine binary (0.0.0.0).
- **No metadata patch was applied.** The previous claim "no assembly-reference compatibility patch is required" is too broad and is withdrawn. No production files were changed by the test.
- **Next gate:** add a separate-process test of the default .NET 8 AssemblyLoadContext using the same two DLLs, then reproduce the exact `Parser.SerializeMessage(new Message(...))` path. Compare default-context and explicit-resolver outcomes before deciding whether a custom resolver or a packaging/reference correction is appropriate.

---

### 2026-12-14 — Added default .NET 8 resolver probe using production Parser source

- Linked the production `ChatServer/Protocol/Parser.cs` and `Message.cs` into `Pepperspray.LegacyAssemblyTest`; the harness now compiles and invokes the exact `Parser.SerializeMessage(new Message(...))` path rather than only calling BinaryExtender by reflection.
- Changed test-project binary references from loose content copies to explicit assembly references with `Private=true`, so the test output dependency manifest records both legacy assemblies as application dependencies, matching the server's deployment model more closely.
- Added a default-context probe and made the harness fail if that probe fails, even when the explicit custom resolver round-trip succeeds.
- Kept the custom resolver test as a separate diagnostic comparison. No production server source, legacy DLL, event name or payload contract was changed.
- **Status:** committed; awaiting owner Windows execution and CI result. A successful explicit-resolver test alone is not considered closure.

---

### 2026-12-14 — Fixed diagnostic harness compile blocker

- **Owner result:** compiling linked production `Parser.cs` failed with CS0234 because it imported `pepperspray.CIO`, while the isolated diagnostic project intentionally does not compile the full CIO subsystem.
- **Inspection:** `Parser.cs` does not reference any types from `pepperspray.CIO`; the import was unused.
- **Correction:** removed only the unused `using pepperspray.CIO;` directive from production `Parser.cs`. No runtime behavior, protocol data, or message serialization code changed.
- **Commit:** `6b66281b74ec7d2ace7d993927fca70fa2b6fd45`.
- **Status:** awaiting owner rerun and Windows CI.

---

### 2026-12-14 — Default resolver failure reproduced; fallback probe added

- **Owner result:** production-linked `Parser.SerializeMessage` fails in the default .NET 8 context with `FileNotFoundException: UnityEngine, Version=1.0.0.0`; the original custom-ALC `NodeServerEvent` round-trip still passes.
- **Conclusion:** the failure is specifically assembly resolution in the default context, not absence of the file and not a failure of the legacy serializer after the assembly has been loaded.
- **Next experiment:** diagnostic harness now registers a narrowly scoped `AssemblyLoadContext.Default.Resolving` callback for the simple name `UnityEngine`, loading only the repository's `UnityEngine.dll` by absolute path, then invokes the production-linked Parser. This is diagnostic only; no server startup or production resolver behavior is changed.
- **Warnings:** nullable warnings are from compiling legacy nullable-oblivious source in the standalone nullable-enabled test project; they do not represent runtime failures. They will be isolated from the test's own warning policy after the resolver experiment.
- **Status:** awaiting owner rerun and Windows CI. No production binary or wire-protocol changes.

---

### 2026-12-15 — Production resolver implementation after owner PASS

- **Owner validation:** default-context production-linked `Parser.SerializeMessage` succeeded after a `Resolving` callback loaded the app-local repository `UnityEngine.dll`; frame length was 42 bytes. Original legacy `NodeServerEvent` round-trip also passed.
- Added `SharedServices/LegacyAssemblyResolver.cs`. It registers once on `AssemblyLoadContext.Default.Resolving`, handles only the simple name `UnityEngine`, and loads only `AppContext.BaseDirectory/UnityEngine.dll`. Missing file produces an explicit FileNotFoundException.
- Configured the resolver at the beginning of `pepperspray.Main`, before logger, configuration, DI, or server listener initialization.
- Linked the exact production resolver source into `Pepperspray.LegacyAssemblyTest`; its default Parser probe now calls the same `Configure()` method rather than maintaining a test-only resolver implementation.
- No changes to either legacy DLL, Networking AssemblyRef metadata, parser message names, payload shape, or binary serialization.
- **Status:** production implementation committed; Windows CI and owner rebuild/runtime verification pending. The 42-byte test frame is a serialization probe, not proof of game-client wire compatibility or successful live player login.

---

### 2026-12-15 — Owner main-server startup after UnityEngine resolver integration

- **Machine/path:** owner Windows PowerShell, checkout `C:\\3DX`; exact local Git HEAD not included in the output.
- **Build:** `dotnet build .\\pepperspray\\pepperspray.net8.csproj -c Debug` — PASS, 0 errors, 1 warning NETSDK1206 for package RID `alpine-x64` in SQLitePCLRaw.lib.e_sqlite3.
- **Protocol/resolver harness:** `dotnet run --project .\\tools\\Pepperspray.LegacyAssemblyTest\\Pepperspray.LegacyAssemblyTest.csproj` — PASS; default-context production-linked Parser generated a 42-byte frame and legacy NodeServerEvent serialization/deserialization round-trip passed. Nullable warnings remain in linked legacy sources and resolver's nullable return annotation.
- **Runtime:** `Start-Pepperspray.ps1 -Configuration Debug` started `pepperspray v1.4_rc2`; ChatManager initialized; CoreServer listening on `127.0.0.1:8081`, REST API on `127.0.0.1:8080`, LoginServer on `127.0.0.1:8082`.
- **Observed:** no UnityEngine FileNotFoundException appeared during startup. This is the first owner-observed main-server startup after the production resolver was added.
- **Not yet proven:** the MariaDB service creates its connection string in `Database.Inject()` but opens a connection lazily on the first Read/Write. Startup logs alone therefore do not prove the main process connected to MariaDB. No live login/client packet, room, chat, or two-client compatibility test has been performed in this run.
- **Next:** while the server remains running, run the loopback smoke test in a second PowerShell window; rerun the DatabaseAdapterTest with the same database configuration; then perform an authorized login/protocol probe to trigger a real main-process database read.

---

### 2026-12-15 — Owner loopback smoke test and MariaDB adapter/service harness PASS

- **Branch/commit:** owner checkout at `C:\3DX`; exact local HEAD not included in the pasted output.
- **Machine:** owner Windows PowerShell; main Pepperspray Debug server already running with listeners bound to loopback.
- **Loopback command:** `.\recovery\scripts\Test-PeppersprayLocal.ps1`.
- **Loopback actual result:** Chat TCP `127.0.0.1:8081` PASS; Login TCP `127.0.0.1:8082` PASS; REST `http://127.0.0.1:8080/health` PASS; all three checks passed.
- **Expected disconnect diagnostics:** the listener smoke script opens TCP sockets and disposes them without sending protocol payloads. The corresponding LoginServer empty-packet warning and CoreServer client reset (SocketException 10053) are consistent with those short-lived probes and do not indicate a failed listener check or a real game-client login attempt.
- **Database command:** `dotnet run --project .\tools\Pepperspray.DatabaseAdapterTest\Pepperspray.DatabaseAdapterTest.csproj`; password entered through hidden console input.
- **Database actual result:** PASS, 47/47 checks: four production Database.Read/Write lifecycle/concurrency probes plus 43 legacy CRUD assertions. User, Character, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord operations passed; BIGINT .NET-tick mapping and explicit transaction rollback/commit passed.
- **Isolation:** the adapter CRUD checks used seven connection-local MariaDB TEMPORARY tables. They shadowed the permanent table names only on the test connection; permanent application rows were not modified.
- **Warning:** non-fatal CS8603 nullable-return warning at `Database.MariaDb.cs(506,20)`.
- **Result:** **PASS** for 3/3 loopback checks and 47/47 isolated MariaDB adapter/service checks.
- **Limitations:** the adapter harness runs in its own process. It does not yet prove that the already-running main server handled a login request or wrote to MariaDB. No CoreServer player login, character selection, room/group/chat, proxy, restart-persistence or real client compatibility test was performed.
- **Follow-up:** a separate `tools/Pepperspray.LoginIntegrationTest` harness has been added. It creates a random disposable account in `pepperspray_dev`, sends the legacy LoginServer `addr` and `login request` events over loopback, checks `answer=ok` and verifies the main server's token/LastSeenAt update, then deletes the test account. Owner execution is pending.


### 2026-12-15 — Windows CI build of main-process login integration harness PASS

- **Branch/commit:** `feature/chat-runtime-reliability` / `ea290a5a40d8219d1eb0bc62ba30cef208875571`
- **Machine:** GitHub-hosted Windows runner
- **Workflow:** [Pepperspray .NET 8 server build — run 49503505816](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49503505816)
- **Actual result:** all steps passed, including .NET 8 server restore/build, MariaDB adapter harness build, new `Pepperspray.LoginIntegrationTest` build, protocol payload redaction tests, and legacy assembly binding/serialization compatibility probe.
- **Result:** **PASS** for Windows CI build/static checks.
- **Limitations:** CI does not connect to the owner's local MariaDB, start the server, or execute the live login integration harness. Owner execution of `Pepperspray.LoginIntegrationTest` remains pending.


### 2026-12-15 — Expanded LoginServer integration harness Windows build PASS

- **Branch/commit:** `feature/chat-runtime-reliability` / `167c16a103640df202fc1186b61589287ca80cea`
- **Workflow:** [Windows .NET 8 server build — run 49558516794](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49558516794)
- **Actual result:** workflow completed **success**. The server and MariaDB harness built; the expanded `Pepperspray.LoginIntegrationTest` built with **0 warnings / 0 errors**; seven protocol payload-redaction assertions passed; the legacy resolver/parser/binary-serialization round-trip probe passed.
- **New integration assertions prepared for owner execution:** valid login returns `answer=ok` and persists the rotated token/LastSeenAt; invalid password returns `answer=fail`; unsupported protocol returns `answer=expired`; both rejected attempts must leave the valid token and LastSeenAt unchanged. The synthetic user is deleted in `finally`.
- **Limitations:** GitHub CI only builds the integration harness; it does not start Pepperspray or connect to the owner's MariaDB. No live login result or game-client compatibility is claimed.


---

### 2026-12-15 — Latest branch-head Windows CI verification (run #145)

- **Branch/commit:** `feature/chat-runtime-reliability` / `268eb9a2df1bd9e80b079515b865e8583887f3b1` (`docs: note loopback-only database host guard`).
- **Workflow:** [Pepperspray .NET 8 server build — run 49559076242](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49559076242), run number 144.
- **Machine:** GitHub-hosted Windows runner.
- **Job:** `build-server` — completed successfully.
- **Passed steps:** PowerShell script syntax; authentication-log secret leakage checks; .NET 8 server restore/build; MariaDB adapter integration harness build; main-process LoginIntegrationTest harness build; protocol payload redaction tests; legacy assembly binding and binary serialization compatibility probe.
- **Result:** **PASS** for Windows CI build and static/regression checks at the current branch HEAD.
- **Limitations:** the workflow does not start the owner's server, connect to the owner's local MariaDB, execute `Pepperspray.LoginIntegrationTest`, or test CoreServer/game-client/two-client/Socket.IO compatibility.
- **Next gate:** run `dotnet run --project .\\tools\\Pepperspray.LoginIntegrationTest\\Pepperspray.LoginIntegrationTest.csproj` on the owner Windows machine with the Debug server active and loopback-only. Record the full result with secrets redacted.
