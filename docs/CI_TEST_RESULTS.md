# CI server verification log

This file records GitHub Actions results for the Windows/.NET 8 server workflow. A skipped step is not counted as a passing test.

## Run 51260156722

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `5d951db49497309a5aba90f0ce1db4afdb771b52`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** during the server build.
- Passed: checkout, .NET SDK setup, PowerShell script syntax validation, authentication/chat log secret checks, and .NET 8 dependency restore.
- Failed: `dotnet build .\pepperspray\pepperspray.net8.csproj --no-restore --configuration Debug`.
- Compiler diagnostic: `pepperspray/SharedServices/CharacterService.cs(694,1): error CS1022: Type or namespace definition, or end-of-file expected`.
- Not run: MariaDB adapter integration harness build, main-process login integration harness build, protocol payload redaction checks, and legacy assembly compatibility probe. These were skipped after the build failure.
- Diagnosis: an extra closing brace after `DeleteCharacterWhenOffline` prematurely closed `CharacterService`; the namespace closing brace was then reported as unexpected.
- Follow-up: remove the unmatched closing brace and rerun the workflow. No test is marked passed based on this failed run.

Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51260156722

## Run 51260503287

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `d56a37be04b81cb6da83fd92c698b4debb5142ee`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** during the main server build.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell script syntax validation, authentication/chat log secret checks, and .NET 8 dependency restore.
- Failed: `dotnet build .\\pepperspray\\pepperspray.net8.csproj --no-restore --configuration Debug`.
- Compiler diagnostic: `pepperspray/Management/ManagementWebServer.cs(99,27): error CS0246: The type or namespace name 'Nothing' could not be found`.
- Not run: MariaDB adapter integration harness build, main-process login integration harness build, protocol payload redaction checks, and legacy assembly compatibility probe. These were skipped after the build failure.
- Diagnosis: `Nothing` is declared in namespace `pepperspray.CIO` in `CIO/CIO.cs`; `ManagementWebServer.cs` used the type without importing that namespace.
- Follow-up: add the missing `using pepperspray.CIO;` and rerun CI. No test is marked passed based on this failed run.

Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51260503287

## Runs 51262105981 and 51262113809

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `3fe4234f00f6f69ceb6fb13be179e233187a2e85`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** in the main server build for both push and pull-request events.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell script syntax validation, authentication/chat log secret checks, and dependency restore.
- Failed compiler diagnostics (10 errors): `WebApplication.Dispose` unavailable at two sites; `Server.Stop` unavailable at three sites for Watson 2.1.7; generic type inference failed in ChatServerListener and LoginServerListener due to null branches; missing LINQ extension imports in Database.MariaDb.Service.cs (`Select` twice, `Any` once).
- Not run: MariaDB adapter integration harness build, main-process login integration harness build, protocol payload redaction checks, and legacy assembly compatibility probe. These were skipped after the server build failure.
- Diagnosis: lifecycle code called synchronous disposal APIs that the referenced ASP.NET host / Watson package do not expose; the two promise pipelines returned null without a concrete result type; the MariaDB service omitted `System.Linq`.
- Follow-up: use `WebApplication.DisposeAsync`, dispose Watson 2.1.7 servers through `IDisposable`, return explicitly typed null sentinels in both promise pipelines, and import LINQ. No test is marked passed based on these failed runs.

- Push workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51262105981
- Pull-request workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51262113809


## Run 51262592665

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `243dfb6b7514bac2a0713394ff88ab9e58abc807`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** during the main server build.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell script syntax validation, authentication/chat log secret checks, and dependency restore.
- Failed compiler diagnostics (4 errors): LoginServerListener.cs(191) generic type inference for `IMultiPromise<Client>.Map<B>`; RestAPIServerListener.cs(169) called unavailable Watson 2.1.7 `Server.Stop`; ChatServerListener.cs(133) could not resolve `PlayerHandle`; ChatServerListener.cs(167) lambda return type mismatch, cascading from the unresolved player type.
- Not run: MariaDB adapter integration harness build, main-process login integration harness build, protocol payload redaction checks, and legacy assembly compatibility probe. These were skipped after the server build failure.
- Diagnosis and follow-up: explicitly declare the LoginServer map result as `IPromise<Nothing>`, use Watson 2.1.7 `Dispose()` in the REST startup-failure cleanup path, and import `pepperspray.ChatServer.Game` for `PlayerHandle`. No test is marked passed based on this failed run.

Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51262592665


## Runs 51263009720 and 51263017113

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `55ddca5f527ff3fc9db13dd770e52b5dc8063735`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** during the main server build for both push and pull-request events.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell script syntax validation, authentication/chat log secret checks, and dependency restore.
- Failed compiler diagnostics (3 errors): ChatServerListener.cs(162) could not infer the result type for the nested multi-promise Map; LoginServerListener.cs(200) and (201) returned non-generic `IPromise` from the exception handler where `IPromise<Nothing>` was required.
- Not run: MariaDB adapter integration harness build, main-process login integration harness build, protocol payload redaction checks, and legacy assembly compatibility probe. These were skipped after the server build failure.
- Diagnosis and follow-up: explicitly set the ChatServer nested Map result to `IPromise<Nothing>`; use the value-returning `Catch(Func<Exception, Nothing>)` overload in both LoginServer and ChatServer so the promise chain retains its generic result type. No test is marked passed based on these failed runs.

- Push workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51263009720
- Pull-request workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51263017113


## CI coverage expansion — dcc83e4

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Starting commit: `dcc83e46e78c6914eecf51fa241d1aa8bb5deb3a`
- Existing workflow run `51263392728` was still queued when checked; it had not yet produced build or test results.
- Expanded Windows CI to build the MariaDB connectivity smoke harness and management audit harness, and execute management audit rotation/readback scenarios.
- Added both harness directories to push and pull-request path filters so changes to these tests trigger CI.
- The MariaDB smoke harness is build-only in hosted CI because it requires a dedicated local MariaDB instance and credentials; it is not run against a shared or production database.
- The MariaDB adapter and main-process login harnesses remain build-only in hosted CI because they require a running dedicated MariaDB/server runtime. The workflow does not claim these runtime integrations passed.
- The management audit test is isolated in a temporary directory and runs without a database.
- New CI run will provide actual pass/fail evidence; no results are pre-marked as passed.


## Run 51264092822

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `75e78701485eccd96b24c9b1b71b7b0d272a9fb5`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** during the main server build.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell script syntax validation, authentication/chat log secret checks, and dependency restore.
- Failed compiler diagnostics (4 errors): `ChatServer/ChatServerListener.cs(188)` returned a value from a void-returning Catch handler; `LoginServer/LoginServerListener.cs(286)` returned `Nothing` where the wrapped event-stream promise required `IPromise<Nothing>`, producing two additional lambda conversion errors.
- Not run: MariaDB adapter harness build, main-process login harness build, MariaDB connectivity smoke harness build, management audit harness build/run, protocol redaction tests, and legacy compatibility probe. All were skipped after the server build failed.
- Diagnosis and follow-up: the event-stream `Map` callbacks wrap promises as values. Explicitly flatten those nested promises before attaching typed Catch/Then handlers, and keep the message-processing completion chain typed as `IPromise<Nothing>`. No test is marked passed based on this failed run.

Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51264092822


## Run 51264687129

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `15d19634e42e88285499c0415a65e1a87e28a98e`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** in the MariaDB adapter integration harness build. The main .NET 8 server project compiled successfully.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell syntax validation, authentication/chat log secret checks, dependency restore, and main server build.
- Failed compiler diagnostic: `SharedServices/Database.MariaDb.cs(647,30)` could not resolve `OfflineMessageDelivery` when the adapter source was linked into its isolated harness. The companion `OfflineMessageRecipient` projection was also absent from the harness model set.
- Not run: main-process login harness build, MariaDB connectivity smoke harness build, management audit harness build/run, protocol redaction tests, and legacy compatibility probe. These were skipped because the adapter harness build failed.
- Fix: add the two production-compatible offline-message projection DTOs to the adapter harness's `LegacyModels.cs`; this keeps the isolated test model set aligned with the linked production adapter without importing SQLite-only model attributes.
- No integration test result is marked passed; this run only confirms the main server compilation before the harness compilation failure.

Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51264687129


- CI trigger follow-up: added `tools/Pepperspray.DatabaseAdapterTest/**` to pull-request path filters as well as push filters, so changes to the isolated adapter harness are validated on both event types.


## Runs 51265142622 and 51265149469

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `c6ed59d51db56ef460839b5d8b9a5780be3b7995`
- Workflow: `Pepperspray .NET 8 server build`
- Result: **Failed** while compiling the MariaDB adapter integration harness; push and pull-request runs failed at the same step.
- Passed: checkout, .NET SDK setup (8.0.428), PowerShell syntax validation, authentication/chat log secret checks, dependency restore, and the main .NET 8 server build.
- Failed compiler diagnostic: `tools/Pepperspray.DatabaseAdapterTest/Program.cs(288,8): CS1061` — the harness called `BlacklistInsert`, but the production adapter exposes the legacy-compatible `BlacklistInsertIfAbsent` and `BlacklistDeleteIfExists` methods.
- Not run: main-process login harness build, MariaDB connectivity smoke harness build, management audit harness build/run, protocol redaction tests, and legacy compatibility probe. These were skipped after the adapter harness build failure.
- Fix: align the adapter harness with the implemented production API; exercise successful insert, duplicate-pair rejection, lookups, successful delete, and missing-pair delete. Add the unique (UserId, ViolatorId) key to the connection-local temporary blacklist table so the duplicate test matches the production schema constraint.
- This was a compile failure in test harness code, not a failure of the main server build. No database runtime integration result is marked passed.

- Push workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51265142622
- Pull-request workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51265149469


## Runs 51267659104 and 51267665328 — full Windows CI success

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `ba076a15342d14f2c7d158d5a597cbecab67c6ee`
- Result: **Success** for both push and pull-request workflows.
- Passed on both runs: dependency restore; main .NET 8 server build; MariaDB adapter harness build; main-process login harness build; MariaDB connectivity smoke harness build; management audit harness build and execution; protocol payload redaction tests; legacy assembly binding/binary serialization compatibility probe; PowerShell syntax validation; authentication/chat secret-leak checks.
- Important scope: the adapter and login harnesses were only compiled in these Windows runs. The MariaDB smoke harness was also only compiled. They were not runtime integration passes in these two runs.
- Push workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51267659104
- Pull-request workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51267665328

## MariaDB runtime integration coverage added

- Date: 2026-12-23
- Starting commit: `ba076a15342d14f2c7d158d5a597cbecab67c6ee`
- Added a separate Ubuntu CI job with a disposable MariaDB 10.11 service and the actual production migrations applied to a fresh `pepperspray_dev` schema.
- The job is designed to execute (not merely compile) the adapter integration harness, including CRUD, duplicate blacklist protection, transaction commit/rollback, pooled Database.Read/Write lifecycle and serialized writer checks, then execute the MariaDB schema/connectivity/Dapper smoke test.
- The database is ephemeral to the GitHub Actions job. It uses synthetic CI credentials and does not connect to any developer, shared, or production database.
- Added migration files and the login integration harness to the appropriate path filters so changes to them trigger validation.
- Result: pending CI for the commit that introduces this job. No MariaDB runtime result is marked passed until that job completes.


## Run 51268670175 — MariaDB migration client TLS mismatch

- Date: 2026-12-23
- Branch: `feature/chat-runtime-reliability`
- Commit tested: `7fc1cde83b20139b5c3450ffbea13089433925ac`
- Result: **Failed** in the isolated `mariadb-integration` job. The Windows `build-server` job completed successfully.
- Passed on this run: Windows .NET 8 restore and server build; MariaDB adapter, login, and smoke harness builds; management audit harness build and execution; protocol redaction tests; legacy compatibility probe; PowerShell syntax validation; authentication/chat secret-leak checks; MariaDB service container initialization and client installation.
- Failed: applying the production migrations to the disposable MariaDB 10.11 service. The MariaDB CLI reported `ERROR 2026 (HY000): TLS/SSL error: SSL is required, but the server does not support it`.
- Not run: MariaDB adapter CRUD/locking/transaction runtime tests and MariaDB connectivity/schema smoke tests; both were skipped because migration setup failed.
- Diagnosis: the hosted MariaDB client attempted TLS against the ephemeral CI service, which is intentionally configured without TLS. This is a CI client/server transport configuration mismatch, not evidence of a migration SQL failure.
- Fix queued in the follow-up commit: explicitly pass `--skip-ssl` to the migration client for this isolated, non-production service. Also add `database/migrations/**` to pull-request path filters so migration changes trigger PR validation.
- Workflow: https://github.com/FORME-TEAMS/pepperspray/actions/runs/51268670175
- No MariaDB runtime test is marked passed by this run.


## Successful validation on 078ef383 — 2026-12-23

- Commit: `078ef3831487fd90fb21cc1d28fc96f4d58c6aa0`
- Push run **51269445340**: success — https://github.com/FORME-TEAMS/pepperspray/actions/runs/51269445340
- Pull request run **51269453515**: success — https://github.com/FORME-TEAMS/pepperspray/actions/runs/51269453515
- Both runs completed with both `build-server` and `mariadb-integration` jobs successful.
- Windows build job passed: .NET restore and server build; adapter, login, MariaDB smoke, and management-audit harness builds; management audit rotation tests; protocol payload redaction tests; legacy assembly binding/binary serialization compatibility probe; PowerShell syntax validation; authentication/chat secret-leak checks.
- Isolated MariaDB runtime job passed: MariaDB 10.11 service initialization; all four production SQL migrations applied; MariaDB adapter CRUD, locking, and transaction integration tests executed successfully; MariaDB connectivity and schema smoke tests executed successfully.
- The MariaDB integration job used a disposable CI service database and synthetic CI credentials; no developer, shared, or production database was used.
- This successful run supersedes the earlier TLS setup failure recorded under run 51268670175. That failure remains in the history and is not counted as a passing test.
- Scope limitation: the login integration harness was built, not run as an end-to-end live server login test. A Windows server runtime session and its complete live login path remain unverified.


## Protocol parser regression coverage added — 2026-12-23

- Commit: `8d54c71253348f68776b09ef35efa54f2180a769`
- Expanded `tools/Pepperspray.ProtocolTest` from message-log redaction checks to link and exercise the production protocol parser and legacy assembly resolver.
- New assertions cover valid serialize/parse round-trip, event name and payload preservation, consumed-frame length, incomplete TCP frame retention, null input, negative offsets and offsets beyond the buffer.
- Result: **PASS** in Windows CI run [51272600975](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51272600975), run #519, for commit `8d54c71253348f68776b09ef35efa54f2180a769`. The `Run protocol payload redaction tests` step completed successfully; the full workflow and isolated MariaDB integration job also succeeded.


## Administrative currency parser regression coverage added — 2026-12-23

- Source fix: `/amoney` now uses `Int32.TryParse` through the shared `AdminCommandParsing` helper, returning invalid usage for malformed or overflowing values. The catch path now uses `throw;` to preserve the original stack when unexpected errors propagate.
- New test project: `tools/Pepperspray.AdminCommandTest`.
- Assertions cover zero, Int32 min/max, whitespace and explicit sign compatibility, positive/negative overflow, malformed input and null input.
- CI workflow now builds and runs this harness on Windows and includes it in both push and pull-request path filters.
- Result: **PENDING CI**. These assertions are not counted as passed yet.


## Administrative room-priority race fix — 2026-12-23

- Moved `/aroom priority` room lookup and priority toggle into `ChatManager.ToggleManagementRoomPriority`, protected by the same manager lock used by room close/removal and management room updates.
- The operation now rejects empty/oversized identifiers and reports a missing room without mutating a stale or replacement room instance.
- `/aroom close` now returns the standard usage response when its room identifier is omitted, rather than throwing from `ElementAt(1)`.
- This is a source change; Windows CI validation is pending. No runtime test is claimed yet.


## Administrative room identifier validation — 2026-12-23

- Extended the shared side-effect-free admin argument parser with room-identifier normalization and a 128-character limit.
- Both `/aroom priority` and `/aroom close` now reject missing, blank, and oversized identifiers before world lookup. The priority mutation itself remains protected by the ChatManager lock.
- Extended the Windows admin parser harness with trim, maximum-length, oversized, blank and null identifier cases. CI validation is pending.


## Atomic administrative room closure — 2026-12-23

- Replaced the `/aroom close` unlocked world-dictionary lookup followed by a later close call with `UserRoomService.TryCloseAdminRoom`.
- Room lookup, instance selection, lobby membership detachment and registry removal now happen under the same ChatManager lock. Notification writes are still created after releasing that lock.
- The service shares the close implementation with management API closure while preserving the existing policy distinction: management API protects permanent rooms; the explicit admin shell command retains its previous ability to close them.
- This closes the stale-ID/replacement race and avoids concurrent unsynchronized dictionary reads. CI validation is pending.


## Administrative room-close race fix — 2026-12-23

- Commit: `8424b41114f58d21457e3b7e74de3d3dd4c56f0c`.
- Moved administrative room lookup and removal into `UserRoomService.TryCloseAdminRoom`, sharing the atomic close implementation while preserving the management API's permanent-room protection policy.
- Result: **PASS** in push CI run [51273623315](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51273623315), run #535, and PR run [51273633381](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51273633381), run #536. Both Windows build/test and isolated MariaDB integration jobs completed successfully.

## Competitive feature review — 2026-12-23

- Added `docs/COMPETITIVE_FEATURE_GAP.md` based on the publicly accessible 3DXChat 3.4 announcement, 3.3 release notes and update highlights.
- Server-relevant comparison: reconnect/resume, recent World/Local chat replay, chat-history durability, room-entry performance measurement, group/room stale-state handling and transactional gift economy.
- No test result is implied by this documentation-only research entry. The 3.4 detailed patch notes were not accessible beyond the announcement summary.
