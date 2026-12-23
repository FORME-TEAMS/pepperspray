# Pepperspray Remastered — Project Status

**Last updated:** 2026-12-21  
**Roadmap:** [ROADMAP.md](ROADMAP.md)  
**Migration plan:** [NET8_MARIADB_MIGRATION.md](NET8_MARIADB_MIGRATION.md)  
**Architecture decisions:** [ARCHITECTURE_DECISIONS.md](ARCHITECTURE_DECISIONS.md)  
**Supported server OS:** Windows only  
**Active work branch:** `feature/chat-runtime-reliability` (draft PR #3; based on `recovery/direct-net8-mariadb`)  
**Legacy baseline:** `master` at `e6afef4a49666d6c45630d3844a96dbb2328d414`

## Approved decisions

- [x] Target .NET 8 for the direct server modernization (explicit owner choice).
- [x] MariaDB will replace SQLite as the primary runtime database.
- [x] Modernize the existing server project directly; no parallel clean-room server.
- [x] Windows remains the only supported server build/runtime/deployment OS.
- [x] Keep the Node.js Socket.IO proxy initially.
- [x] Keep the .NET Framework 4.0 game plugin isolated until its role and compatibility requirements are understood.

**Runtime lifecycle warning:** .NET 8 reached end of support on 2026-11-10. This choice is recorded as requested, but the runtime will not receive further Microsoft security servicing. Before public/production deployment, explicitly revisit moving to a supported LTS release. See [Microsoft's .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy).

## Current state

| Area | Status | Evidence / notes |
|---|---|---|
| Legacy repository and baseline | Done | `FORME-TEAMS/pepperspray`; baseline commit `e6afef4a49666d6c45630d3844a96dbb2328d414` |
| Windows-only platform decision | Accepted | Windows development, build, test and hosting only |
| Recovery foundation | Implemented | PowerShell preflight, initializer, launchers, sample config and Windows CI checks |
| Owner Windows preflight/config initialization | Passed | Earlier user-provided preflight output confirms scripts executed and local config/database directory were created |
| .NET SDK 8 | Verified installed | `8.0.428` at `C:\Program Files\dotnet\sdk` |
| .NET 8 runtime | Verified installed | `Microsoft.NETCore.App 8.0.34` and `Microsoft.AspNetCore.App 8.0.34`; older 8.0.28 also present |
| Other SDKs | Verified installed | .NET SDK 9.0.315 and 10.0.301 |
| Default SDK selected by repository | .NET 8.0.428 pinned | Root `global.json` selects SDK 8.0.428 with latest-patch roll-forward; run `dotnet --version` from the repository root to verify the pin is active |
| SDK pin | Added to this branch | Root `global.json` pins SDK 8.0.428 with latest-patch roll-forward for reproducible net8 builds |
| Windows environment | Needs confirmation | Latest `dotnet --info` reports OS version 10.0.19045 (Windows 10 22H2); an earlier preflight note says Windows 11. Confirm whether this is the same machine/session and record edition/build |
| Visual Studio 2022 Build Tools | Owner-reported available | Earlier output reported VS Build Tools; current `dotnet --info` does not prove MSBuild components for legacy project needs |
| Git / Python / C++ v143 / Windows SDK / CMake | Owner-reported available | Exact versions not yet recorded |
| XAMPP database service (Control Panel label: MySQL) | Verified by owner SQL query | MariaDB Server `10.11.16`, TCP port `3306`; SQL version query succeeded. Dedicated database `pepperspray_dev` was created successfully by `LifeGold`; application-level .NET connection and table privileges still need verification |
| Node/npm | Not verified in latest output | Record `node --version` and `npm --version` |
| NuGet restore for legacy solution | Owner-reported partial success | Prior console summary reported 38 packages restored; legacy full-solution restore/build was not yet clean |
| Legacy main server project | Retained unchanged as fallback | Old-style csproj, .NET Framework 4.6.1, Debug x86, explicit Compile/Reference entries, packages.config; the side-by-side SDK project is the .NET 8 runtime target |
| Legacy plugin | Isolated / not converted | .NET Framework 4.0; machine-specific game DLL paths |
| Socket.IO proxy | Keep unchanged initially | Separate Node.js project with Express/Socket.IO/Winston and lockfile |
| Legacy baseline storage | SQLite retained for comparison | Old `pepperspray.csproj` and `SharedServices/Database.cs` remain untouched; new .NET 8 project excludes the old Database service and compiles the MariaDB implementation |
| MariaDB schema | Applied and verified by owner | `pepperspray_dev` contains all seven expected legacy tables (`SHOW TABLES`: 7 rows). Column/index details and data CRUD still need separate verification |
| Missing external assembly audit | Open blocker | Main csproj includes machine-specific paths for Spike.Runtime, ThreeDXChat.Networking and UnityEngine; Spike.Runtime is not in tracked tree |
| .NET 8 SDK-style project conversion | Side-by-side project created; Windows CI build PASS | Added `pepperspray/pepperspray.net8.csproj` targeting `net8.0-windows` x64. Legacy project file remains untouched. The new project preserves the legacy explicit compile inventory, excludes the old SQLite `SharedServices/Database.cs`, and includes the MariaDB service/adapter. |
| Main server build on .NET 8 | Windows CI PASS; owner-local build PASS | Latest Windows CI run `49366756541` passed PowerShell syntax, static log guards, .NET 8 server restore/build, MariaDB adapter harness build and protocol redaction assertions. Earlier server build reported 42 warnings and 0 errors. |
| .NET 8 MariaDB smoke test | PASS (owner-run) | Owner output confirms MySqlConnector connected to MariaDB 10.11.16 at 127.0.0.1:3306 using `LifeGold`; all seven tables found; Dapper INSERT/SELECT and BIGINT .NET-tick round-trip passed. This is an isolated smoke test, not yet main-server integration |
| Legacy MariaDB CRUD adapter | PASS — owner-run 43 CRUD assertions | User, Character, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord passed against seven connection-local temporary tables, including BIGINT tick round-trips. Permanent application tables were not changed. |
| Main Database service integration seam | PASS — 4 lifecycle probes and 47 assertions (owner-run) | `Read`, materialized `IEnumerable`, `Write`, and serialized concurrent writes passed against the isolated MariaDB harness. The adapter now wraps each write callback in a MariaDB transaction; latest CI also builds the harness. |
| REST listener startup path | Implemented; runtime not yet run | Watson 2.1.7 startup waits for `IsListening`; `/health` is registered. Build success does not prove a running process. |\n| Loopback listener smoke test | Added; PowerShell syntax CI PASS | `Test-PeppersprayLocal.ps1` refuses non-loopback config, probes Chat/Login TCP and checks REST `/health`; it does not authenticate or test MariaDB/client protocol. |\n| Gameplay reliability review | Code changes + Windows CI PASS | Atomic lobby slowmode, expulsion-record locking, room-owner authorization/duplicate protection, group ID uniqueness/idempotent login joins, and synchronized world player removal. End-to-end multiplayer tests remain pending. |\n| Login listener lifecycle | Code changes + Windows CI PASS | Session token is associated with its client, disconnected sessions are removed without deleting a replacement connection, and broadcasts await write promises. Client protocol validation remains pending. |\n| Main .NET 8 server startup | PASS (owner-run) | CoreServer, REST and Login listeners started on loopback; UnityEngine resolver exception absent. Clean shutdown/restart still pending. |
| Loopback listener/health test | PASS (owner-run, 3/3) | Chat/Login TCP and REST `/health` HTTP 200/body `ok`. The probe opens and closes TCP sockets without sending game protocol messages; disconnect diagnostics are expected. |
| MariaDB adapter/service harness | PASS (owner-run, 47/47) | Four production Database.Read/Write lifecycle/concurrency probes plus 43 legacy CRUD assertions against seven connection-local temporary tables. |
| Main-process LoginServer/MariaDB integration | Harness added; owner run pending | Disposable synthetic account probe verifies main-process login request, DB read/write, rotated token persistence and cleanup. Does not test CoreServer/game client. |
| Game-client compatibility | Not tested | CoreServer player authentication, character selection, room/group/chat and two-client compatibility remain open. |
| Security review | In progress | Login/chat payload log redactions are guarded in CI. Legacy password/token compatibility, dependency advisories and protocol risks still require review |

## Verified local toolchain report

Source: owner-provided `dotnet --info`, `dotnet --list-sdks` and `dotnet --list-runtimes` output, plus owner-provided successful XAMPP MariaDB version query, 2026-12-14.

- OS reported by .NET host: Windows, version `10.0.19045`, RID `win-x64`.
- SDK pin added at repository root: `8.0.428`; verify from repository root with `dotnet --version`.
- Active MSBuild: `18.6.4+96856fd72`.
- Installed SDKs: `8.0.428`, `9.0.315`, `10.0.301`.
- Installed .NET runtimes include `Microsoft.NETCore.App 8.0.34` and `Microsoft.AspNetCore.App 8.0.34`; 8.0.28, 9.0.17 and 10.0.9 are also listed.
- .NET 8 SDK and runtime are present. The side-by-side server project has since passed Windows CI restore/build and owner-local restore/build.
- MAUI/iOS/Android/Mac Catalyst workloads are listed, but they are not required for this Windows server project. Do not run `dotnet workload restore` for the server migration.
- The initial `dotnet --info` reported no `global.json`; this branch now adds one to select SDK `8.0.428` consistently.
- XAMPP SQL query returned `10.11.16-MariaDB`, `MariaDB Server`, port `3306`; this confirms the local database engine/version and successful CLI query, not yet a connection from the Pepperspray process.

## Verified repository facts

- Top-level solution: `pepperspray.sln`.
- Projects: `pepperspray`, `peppersprayPlugin`, `pepperspraySocketIOProxy`.
- Main server target framework: .NET Framework 4.6.1.
- Main server Debug configuration currently targets x86.
- Plugin target framework: .NET Framework 4.0.
- Main project uses `packages.config` and explicit assembly references.
- Main project references `Spike.Runtime.dll` through a machine-specific path outside the repository. This DLL is not present in the tracked baseline tree.
- Main project contains machine-specific HintPaths for `ThreeDXChat.Networking.dll` and `UnityEngine.dll`, as well as tracked copies under `pepperspray/dlls`. Their usage, origin and redistribution rights require verification.
- Main project REST listener uses legacy Watson 2.1.7 and HttpMultipartParser. The Watson/IpMatcher input-validation advisory requires a separate compatibility-aware HTTP-layer upgrade before public exposure; do not treat the current build as a security sign-off.
- Main database wrapper uses a custom in-repository SQLite implementation and creates tables for `Character`, `User`, `PhotoSlot`, `FriendLiaison`, `Gift`, `OfflineMessage` and `BlacklistRecord`.
- The Socket.IO proxy is a separate Node.js project.
- The existing game plugin has .NET Framework 4.0 and absolute game DLL paths; it is not automatically part of the .NET 8 server conversion.

## Confirmed recovery work

- [x] Created isolated `recovery/phase-0-foundation` branch; `master` remains unchanged.
- [x] Added project landing page, initial roadmap, status, audit and Windows build guide.
- [x] Added read-only Windows preflight script.
- [x] Added loopback-only sample runtime configuration.
- [x] Added PowerShell runtime-data initializer and Windows launchers.
- [x] Redacted sensitive authentication/proxy values from targeted logs.
- [x] Excluded generated runtime configuration, SQLite data and proxy logs from Git.
- [x] Added Windows GitHub Actions validation for PowerShell syntax, config generation, Node syntax, log regression, idempotence and Git-ignore checks.
- [x] Ran preflight and local config initialization on owner's Windows machine.
- [x] Created modernization branch `recovery/direct-net8-mariadb` from the recovery foundation.
- [x] Captured installed .NET SDK/runtime versions from the owner.
- [x] Added root `global.json` pinning .NET SDK `8.0.428`.
- [x] Owner confirmed XAMPP database engine is MariaDB Server 10.11.16 on port 3306 using a successful SQL query.
- [x] Owner created the dedicated `pepperspray_dev` database successfully using the `LifeGold` account.
- [x] Owner verified `LifeGold` can create and drop a temporary table inside `pepperspray_dev`.
- [x] Added an initial MariaDB DDL migration for the seven legacy entity tables and documented the SQLite-to-MariaDB mapping.
- [x] Owner applied the migration and verified all seven expected tables are present in `pepperspray_dev`.
- [x] Added an isolated .NET 8 MySqlConnector/Dapper smoke-test project.
- [x] Changed the smoke test to request its password through hidden console input, removing the fragile PowerShell SecureString-to-environment conversion.
- [x] Upgraded the smoke-test MySqlConnector dependency from 2.4.0 to 2.6.2 to move beyond the affected versions for GHSA-473q-m89c-ghf8.
- [x] Owner reran the .NET 8 MariaDB smoke test successfully: connection, seven-table discovery, Dapper INSERT/SELECT, and BIGINT .NET-tick round-trip all passed.
- [x] Owner reran tools/Pepperspray.DatabaseSmokeTest against MariaDB Server 10.11.16 at 127.0.0.1:3306: all seven permanent legacy tables found; isolated Dapper INSERT/SELECT and BIGINT .NET-tick round-trip passed.
- [x] Added an initial MariaDB implementation of the legacy database operation surface in `Database.MariaDb.cs`.
- [x] Added an isolated adapter integration harness that shadows all seven real table names with connection-local TEMPORARY TABLEs; it is ready for owner execution.
- [x] Run adapter harness after explicit BIGINT tick mapping fix; owner output confirms all 43 assertions passed across seven entity groups, including DateTime tick read/update checks.
- [x] Add and owner-verify the MariaDB-backed `Database` service wrapper; `Read`, materialized `IEnumerable`, and `Write` lifecycle probes all passed.

## Current blockers / risks

1. .NET 8 is end-of-support as of 2026-11-10; explicit production lifecycle risk.
2. The latest host output identifies Windows build 19045, while earlier notes say Windows 11; confirm the actual OS edition/build before using it as a long-lived server host.
3. `Spike.Runtime.dll` is missing from the tracked source tree and referenced through a machine-specific path. Verify whether source actually uses it and establish a legitimate source if required.
4. `ThreeDXChat.Networking.dll` and `UnityEngine.dll` references need a source-usage audit and rights/provenance review.
5. The main project is an old-style .NET Framework project. SDK-style conversion may surface API and package incompatibilities.
6. The existing game plugin remains .NET Framework 4.0 and must be kept separate from the server conversion.
7. SQLite data model attributes and custom query helpers need a mapping plan before moving to MariaDB.
8. Preserve the legacy client/server protocol until compatibility tests prove changes safe.
9. TCP stream framing must be tested; TCP does not preserve application message boundaries.
10. Legacy MD5 password/token construction and any remaining secret logging require a compatibility-aware security migration.
11. No licence was found in the repository metadata during initial inspection; do not assume game-related binaries can be redistributed.

## Current sprint

**Sprint 3 — Private runtime validation (in progress; next gate is live main-process LoginServer/MariaDB integration)**

Latest verified repository evidence:
- Active branch: `feature/chat-runtime-reliability`.
- PR #3 remains open and draft; current branch HEAD: `268eb9a2df1bd9e80b079515b865e8583887f3b1`.
- Windows CI run [49559076242](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49559076242) tested that exact HEAD and completed successfully. Its `build-server` job passed PowerShell syntax, authentication-log secret checks, .NET 8 restore/build, MariaDB adapter harness build, main-process LoginIntegrationTest harness build, all 7 protocol redaction assertions, and the legacy assembly binding/binary-serialization probe.
- The CI workflow did not start the server, connect the server process to MariaDB, execute the live login handshake, authenticate a game client, or test room/group/chat traffic.

Next tasks:
1. [x] Resolve UnityEngine dependency identity mismatch without modifying either legacy DLL or the wire protocol: the production `LegacyAssemblyResolver` loads the app-local UnityEngine assembly; owner serializer probe and main-server startup passed. Continue to retain the resolver regression test.
2. [ ] Owner Windows checkout: verify branch, clean worktree, exact HEAD and SDK pin.
3. [ ] Run the read-only Windows preflight; record OS/MSBuild/NuGet/Node/npm and resolve missing-reference questions through source audit only.
4. [ ] Confirm the generated runtime XML remains loopback-only; keep credentials in process environment and out of logs/repository.
5. [x] Start the .NET 8 server in Debug; owner console confirms Chat/REST/Login listener binds. Clean shutdown evidence remains pending.
6. [x] Run `Test-PeppersprayLocal.ps1`; owner output confirms Chat/Login TCP reachability and REST `/health` HTTP 200/body `ok`.
7. [~] Database smoke test confirms MariaDB 10.11.16 connectivity, all seven permanent legacy tables and isolated Dapper INSERT/SELECT + BIGINT tick round-trip. Still verify DB operations through the running main server process and persistence after restart.
8. [ ] Build repeatable two-client protocol coverage for authentication, reconnect, room/group membership and event/chat delivery; preserve legacy wire names, payload formats and sequencing.
9. [ ] Start the unchanged Node proxy loopback-only only after backend listeners pass; verify proxy-to-chat upstream.
10. [ ] Record each result in `docs/TEST_RESULTS.md` with exact commit, environment, commands, expected/actual output and redacted logs.

**Not yet verified:** successful CoreServer welcome-message serialization after resolving UnityEngine identity mismatch, server-process MariaDB connection/CRUD and restart persistence, clean shutdown, real game-client login, two-client room/group/chat behaviour and Socket.IO proxy integration.

The next hands-on gate requires the owner's Windows environment. GitHub-hosted CI cannot prove access to that machine's local MariaDB instance or its authorized game client.
 
## Update protocol

At the end of each work session, update completed tasks and evidence, blockers, changed files/commit SHA, tests and next actions. Never mark build or runtime work complete solely because code was written.


**Legacy assembly compatibility investigation (in progress)**
- Confirmed the repository tracks both legacy binaries from the 2019 history; their original external provenance is unknown.
- Confirmed UnityEngine binary version 0.0.0.0 vs Networking AssemblyRef 1.0.0.0; source and runtime UnityEngine files are byte-identical.
- Added a .NET 8 Windows diagnostic harness to test the original serialization path and a temporary-copy-only AssemblyRef alignment experiment. No production binary or wire-protocol code changed. Awaiting Windows execution and output review.


**Legacy serializer test update:** owner-run round-trip of the original NodeServerEvent passed in a custom collectible AssemblyLoadContext that explicitly resolves DLLs by simple name. This validates serialization after successful dependency resolution, but does not validate the default .NET 8 application resolver used by the main server. Next: default-context and exact Parser.SerializeMessage reproduction. No production assembly metadata has been changed.


**Default resolver probe added:** the diagnostic project now compiles the production Parser.cs/Message.cs and calls Parser.SerializeMessage under the test app's default AssemblyLoadContext. The project references the same two legacy DLLs as dependencies (rather than loose copied content), and the test fails if the default-context probe fails. Awaiting Windows execution/CI; no production binaries changed.


**Diagnostic harness compile fix:** owner found CS0234 for `pepperspray.CIO` while compiling linked Parser.cs. Verified the namespace import was unused in Parser.cs and removed only that directive. Runtime behavior and protocol unchanged. Awaiting rerun/CI.


**Default .NET 8 resolver finding:** owner confirmed the production-linked Parser fails under default resolution with FileNotFoundException for UnityEngine 1.0.0.0 while the custom AssemblyLoadContext serialization round-trip passes. Added a diagnostic-only default-context Resolving callback for UnityEngine to test explicit path resolution; awaiting owner run. No production code change.


**UnityEngine resolver implementation added:** owner proved the app-local AssemblyLoadContext.Default.Resolving fallback lets production-linked Parser.SerializeMessage produce a 42-byte frame; legacy NodeServerEvent round-trip passes. Added a shared production LegacyAssemblyResolver, configured before server startup, and changed the test to call that exact resolver. Awaiting Windows CI, server rebuild, and live TCP verification. No binary/protocol edits.


## 2026-12-15 runtime update

- Owner rebuilt `pepperspray.net8.csproj`: PASS, 0 errors, one NETSDK1206 RID warning concerning `alpine-x64` in SQLitePCLRaw.
- Owner reran `Pepperspray.LegacyAssemblyTest`: PASS. The production-linked Parser path using the production LegacyAssemblyResolver generated a 42-byte frame; legacy NodeServerEvent round-trip passed.
- Owner started the main .NET 8 server successfully. ChatManager initialized; CoreServer 127.0.0.1:8081, REST 127.0.0.1:8080, LoginServer 127.0.0.1:8082 all reported listening. No UnityEngine FileNotFoundException appeared.
- MariaDB is **not yet proven connected by the main process**: Database.Inject builds the connection string, while actual connection open is lazy and occurs on Read/Write. Startup alone is not DB connectivity evidence.
- Next: run Test-PeppersprayLocal while server remains active, rerun DatabaseAdapterTest, then trigger a real protocol/login request to exercise the main process DB service.


## 2026-12-15 — Owner loopback and MariaDB adapter test update

- Owner reran `Test-PeppersprayLocal.ps1` with the server running: Chat TCP, Login TCP and REST `/health` all PASS (3/3).
- The server log showed the smoke test's short-lived TCP probes connecting and immediately closing. LoginServer consequently reported an empty packet; CoreServer reported a client-side reset (SocketException 10053) after sending its initial greeting. This is expected for this listener-only smoke test: the script does not send a login/game protocol payload.
- Owner ran `Pepperspray.DatabaseAdapterTest`: PASS, 47/47 checks (4 Database.Read/Write lifecycle/concurrency probes plus 43 legacy CRUD assertions). All seven connection-local TEMPORARY tables were used; permanent application rows were not changed.
- Coverage includes User, Character, PhotoSlot, FriendLiaison, Gift, OfflineMessage and BlacklistRecord CRUD, BIGINT tick mapping, transaction rollback/commit, and serialized writes.
- Non-fatal warning: CS8603 nullable return warning in `Database.MariaDb.cs`.
- Added `tools/Pepperspray.LoginIntegrationTest`, a loopback-only test harness that creates a random disposable User row, sends the legacy LoginServer address/login events, verifies the main server's DB read/write and token rotation, and removes the row. The harness has not yet been run by the owner.
- Next: with the Debug server still running, execute `dotnet run --project tools/Pepperspray.LoginIntegrationTest/Pepperspray.LoginIntegrationTest.csproj`. Then review logs for login response and successful cleanup. This does not yet test CoreServer character login or game-client compatibility.


- Windows CI run [49503505816](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49503505816) PASS for commit `ea290a5a40d8219d1eb0bc62ba30cef208875571`. It restored/built the .NET 8 server, built the MariaDB adapter and new LoginIntegrationTest harnesses, ran protocol payload redaction checks, and ran the legacy assembly binding/serialization probe. This CI run does not connect to the owner's local MariaDB or run the live login integration test.


## 2026-12-15 — Login integration negative-path coverage added

- Extended `tools/Pepperspray.LoginIntegrationTest` to run three isolated LoginServer sessions against one random disposable account: valid credentials (`answer=ok`), incorrect password hash (`answer=fail`), and unsupported protocol version (`answer=expired`).
- After the successful login, the test records the persisted token and `LastSeenAt`; after both rejected attempts, it checks that neither value changed.
- The harness still deletes the synthetic account in `finally`, uses only loopback `127.0.0.1:8082`, restricts the database name to `pepperspray_dev`, and never prints the returned session token.
- Windows CI for the latest commit is running; no live owner MariaDB/login execution has been performed. CoreServer/game-client compatibility remains untested.


- Expanded LoginIntegrationTest (valid login, invalid password, unsupported protocol, and post-rejection DB state checks) builds successfully on Windows CI: run [49558516794](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49558516794), commit `167c16a103640df202fc1186b61589287ca80cea`; harness build reported 0 warnings and 0 errors. The workflow's protocol redaction and legacy binary serialization checks also passed. Live MariaDB/LoginServer execution remains pending on the owner's local server.


## 2026-12-21 repository verification refresh

- Verified the active branch `feature/chat-runtime-reliability` currently points to `268eb9a2df1bd9e80b079515b865e8583887f3b1` (commit message: `docs: note loopback-only database host guard`).
- Verified Windows GitHub Actions run [49559076242](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49559076242) for that exact commit: the single `build-server` job and all listed steps completed successfully.
- PR #3 remains open and draft; no merge was performed.
- The next uncompleted owner-side gate remains `dotnet run --project .\\tools\\Pepperspray.LoginIntegrationTest\\Pepperspray.LoginIntegrationTest.csproj` while the Debug server is running and bound to loopback. This is required to prove the main server process actually reads/writes MariaDB. Do not treat CI harness compilation as a live integration pass.


## Automated verification refresh — 2026-12-23

- Active work remains on `feature/chat-runtime-reliability`; PR #3 remains draft. Historical `master` is unchanged.
- Windows CI run [51272600975](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51272600975), run #519, completed successfully for commit `8d54c71253348f68776b09ef35efa54f2180a769`. In addition to the prior server build and checks, the protocol harness now executes the production parser round-trip and malformed/incomplete input assertions.
- The follow-up work adds a pure administrative integer parser used by `/amoney`, so values beyond the signed 32-bit range are rejected as invalid command input rather than escaping as `OverflowException`.
- New `tools/Pepperspray.AdminCommandTest` covers zero, Int32 boundaries, whitespace/sign compatibility, positive and negative overflow, malformed and missing input. The Windows CI workflow builds and runs this harness; its result is pending.
- The corresponding CI workflow also continues to run the disposable MariaDB 10.11 integration job. Run #519 passed both jobs; the later run for administrative parser changes is being validated separately.
- No live server or game client was started for these source-only tests. The main-process login harness remains build-only in CI; live LoginServer/CoreServer/client compatibility is still a separate runtime gate.
- Progress estimate: approximately **83% functional implementation**. This is not a test-pass percentage; the percentage is unchanged by regression-test additions and small input-hardening changes.


## 2026-12-23 — Administrative room operation hardening

- CI run [51272812320](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51272812320), run #526, completed successfully: Windows build/test job and isolated MariaDB integration job both passed. The administrative command parsing harness build and execution passed; protocol parser/redaction, management audit, legacy compatibility, database adapter CRUD/locking/transactions and schema smoke checks also passed.
- New follow-up source change makes `/aroom priority` lookup+toggle atomic under the ChatManager world lock and validates missing `/aroom close` arguments. Its CI result is pending.
- Login integration harness remains build-only in hosted Windows CI; live LoginServer/MariaDB and real game-client sessions remain unverified.
- Functional implementation readiness remains approximately **83%**; test completion is tracked separately.


## Administrative room identifier validation — 2026-12-23

- Extended the shared side-effect-free admin argument parser with room-identifier normalization and a 128-character limit.
- Both `/aroom priority` and `/aroom close` now reject missing, blank, and oversized identifiers before world lookup. The priority mutation itself remains protected by the ChatManager lock.
- Extended the Windows admin parser harness with trim, maximum-length, oversized, blank and null identifier cases. CI validation is pending.


## Atomic administrative room closure — 2026-12-23

- Replaced the `/aroom close` unlocked world-dictionary lookup followed by a later close call with `UserRoomService.TryCloseAdminRoom`.
- Room lookup, instance selection, lobby membership detachment and registry removal now happen under the same ChatManager lock. Notification writes are still created after releasing that lock.
- The service shares the close implementation with management API closure while preserving the existing policy distinction: management API protects permanent rooms; the explicit admin shell command retains its previous ability to close them.
- This closes the stale-ID/replacement race and avoids concurrent unsynchronized dictionary reads. CI validation is pending.


## Competitive feature review — 2026-12-23

- Reviewed the public 3DXChat 3.4 announcement and the accessible 3.3 release notes. The public 3.4 landing summary does not expose detailed backend/protocol changes; detailed beta notes direct readers to Discord and could not be verified here.
- Added `docs/COMPETITIVE_FEATURE_GAP.md` with evidence, server/client classification, current Pepperspray comparison and prioritized work.
- Server-relevant gaps highlighted: end-to-end reconnect/resume verification and persistent recent World/Local chat history. Existing LoginServer token handoff and offline-message queue are not equivalent to those complete user-facing features.
- CI run [51273623315](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51273623315), run #535, completed successfully for the administrative room-close race fix; PR companion run #536 also passed. Both Windows and isolated MariaDB jobs succeeded.
- Functional implementation readiness remains approximately **83%**; competitor research does not itself increase implementation completion.
