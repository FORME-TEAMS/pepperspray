- [x] Make friend-link creation duplicate-safe across server processes: store unordered character pairs in canonical ID order, deduplicate legacy relationships and enforce a unique pair key in MariaDB migration 004 and the SQLite adapter. The in-process lifecycle lock remains responsible for cache synchronization; MariaDB deployments must apply migration 004 before relying on cross-process duplicate prevention. Build and runtime validation remain deferred to the dedicated test phase.\n- [x] Make blacklist removal atomic and lifecycle-safe: delete by account/character pair in one database write, serialize it with character deletion, and return the normal client failure response when the character or ignore relation no longer exists; normalize overflowing blacklist IDs in REST handlers. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Make blacklist insertion atomic and duplicate-safe: serialize character lookup with character deletion, use insert-if-absent semantics in both adapters, deduplicate legacy SQLite rows before creating a composite unique index, and add MariaDB migration 003 to deduplicate existing pairs and enforce the same unique key. MariaDB deployments must apply migration 003 before relying on cross-process duplicate prevention. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Build offline-message delivery projections with sender ID/name and message body inside the same queue-consumption transaction; preserve the existing response shape while removing per-message character lookups and the sender-deletion race between queue removal and response construction. Network delivery after the destructive transaction is still not guaranteed without a client acknowledgement protocol. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Normalize offline-message retrieval error handling: expired/invalid bearer tokens and overflowing character IDs now use the existing client failure response, and unexpected exceptions preserve their original stack traces.
- [x] Make offline-message retrieval deterministic and FIFO by ordering queued records by their insertion ID in both MariaDB and legacy SQLite adapters; no wire-format changes.
- [x] Restrict offline-message status projections to recipient IDs; do not materialize queued message bodies during status checks in either database adapter.
- [x] Replace per-character offline-message status queries with one batched recipient lookup in both MariaDB and legacy SQLite adapters; return a set of recipient IDs with queued messages and preserve false entries for characters without pending messages. Build and runtime validation remain deferred to the planned test phase.
- [x] Serialize offline-message status checks with character creation/deletion and queue mutations; remove the ineffective `lock(this.db)` and take the account's character snapshot plus queue checks under the shared character-cache lifecycle lock. Build and runtime validation remain deferred to the planned test phase.
- [x] Serialize offline-message queue consumption with character deletion and revalidate the session owner and character ownership inside the same write transaction as the queue read/delete, preventing stale authorization from consuming messages after character removal or ownership mismatch. Build and runtime validation remain deferred to the planned test phase.
- [x] Remove remaining session-token values from gift-service warning logs, including missing-record and failed-notification paths; preserve character/gift context without recording authentication credentials. Build and runtime validation remain deferred to the planned test phase.
- [x] Treat out-of-range `/pay` and `/give` amounts as invalid input: `Convert.ToUInt32` can throw `OverflowException` for values above UInt32, which previously escaped the command's validation response. The existing invalid-amount response is now used for both malformed and overflowing amounts. Build and runtime validation remain deferred to the dedicated test phase.\n- [x] Serialize offline-message recipient lookup and insertion with character deletion, preventing a queued message from being committed for a recipient deleted between lookup and insert. Normalize the missing-recipient path to catch `CharacterService.NotFoundException` (while retaining the database not-found guard). Build and runtime validation remain deferred to the dedicated test phase.\n- [x] Remove raw session tokens from friend-request acceptance, friend deletion, and friends-list diagnostic logs; retain character identifiers and operation context for troubleshooting without exposing credentials. Build and runtime validation remain deferred to the dedicated test phase.\n- [x] Delete blacklist entries targeting a character in the same character-deletion transaction, preventing stale ignore records from accumulating after character removal. Build and runtime validation remain deferred to the dedicated test phase.\n- [x] Make character-name lookup case-insensitive and consistent across the online cache and MariaDB/SQLite fallback; serialize name lookup with cache publication and deletion so casing and rename races cannot produce inconsistent results. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Delete queued offline messages in the same character-deletion transaction when the character is either sender or recipient, preventing orphaned messages and stale private content from accumulating after account cleanup. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Make `/amoney` notify only players whose currency adjustment committed; report total or partial insufficient-balance failures to the administrator instead of falsely confirming every selected player was credited. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Redact session tokens and private gift messages from gift-service diagnostics; gift send/delete/photo-slot purchase logs retain only non-secret character and operation identifiers. Build and runtime validation remain deferred to the dedicated test phase.
- [x] Serialize friend-link accept/delete database commits and cache publication with character login/deletion; refresh current cached character instances after commit and emit notifications outside the cache lock.
- [x] Map missing/stale photo-slot records during delete and avatar selection to the normal client failure response instead of leaking them as unexpected server errors.
- [x] Make photo-slot replacement/deletion and avatar selection transactionally revalidate the account, character, and slot; calculate shared-hash references before committing deletion.
- [x] Revalidate account ownership and both character records inside friend-link accept/delete transactions before mutating relationships.
- [x] Revalidate token ownership inside MariaDB transactions for photo-slot purchases, divorce, and character deletion; authorization cannot go stale between the preliminary check and the write.
- [x] Revalidate the gift sender's token ownership and both character records inside the gift transaction before charging currency or inserting the gift; stale/deleted recipients can no longer consume currency.
- [x] Make lifecycle event dispatch continue across failing listeners, aggregate failures, roll back partially initialized login sessions, and always remove offline handles even when logout persistence/listeners fail.
- [x] Make World.FindPlayer tolerate null/empty names, use a single TryGetValue lookup, and safely skip null registry entries during character-ID fallback.
- [x] Harden World account lookup and registration: FindPlayerByUser tolerates null users/handles, and AddPlayer rejects a second active session for the same character ID even when a different name key is supplied.

- [x] Reject duplicate active character-name sessions during World registration and before login event dispatch; only an inactive stale registry entry may be replaced, and registration is serialized with logout by ChatManager's lifecycle lock.

- [x] Make World.RemovePlayer session-identity-safe: a delayed logout from an older PlayerHandle cannot remove a newer connection registered under the same player name; null and empty-name removals are ignored.

# Pepperspray Remastered — Roadmap

- [x] Revalidate photo-upload slot entitlement inside the same MariaDB transaction as slot replacement; the early REST check is no longer the sole guard against a concurrent slot-count change.

- [x] Revalidate gift recipient ownership, session token and gift record inside one MariaDB transaction before deletion; malformed gift identifiers fail closed without a pre-transaction authorization/read race.

- [x] Separate photo upload commit failure cleanup from post-commit old-file garbage collection; a failed reference-count read can no longer delete the newly committed photo, and cleanup failures leave the old asset for later collection.

- [x] Serialize photo-slot replacement/deletion and avatar selection with character login-cache mutations; revalidate ownership in the MariaDB transaction and update cached avatar state only after commit.

- [x] Serialize marriage and divorce with character login-cache mutations; marriage now verifies that the names authorized by the agreement still match the transaction's stored records, and both cached spouse links are updated only after MariaDB commits.

- [x] Serialize character name/sex changes with login-cache publication; revalidate account ownership and case-insensitive name uniqueness inside the MariaDB write transaction, then refresh cached name, sex, and appearance only after commit.

- [x] Serialize character appearance/profile writes with the login cache and revalidate token ownership inside MariaDB write transactions; bulk appearance reset is committed as one transaction and refreshes any cached online character instances.

- [x] Guard character deletion against active gameplay sessions: perform the online-session check and the complete MariaDB deletion under ChatManager's lifecycle lock, preventing a concurrent login from publishing the character between the check and commit; active characters receive the existing failure response.

- [x] Serialize character lookup cache reads and database fallback with login publication and deletion, preventing a concurrent lookup from observing a cached character during its removal transaction.

- [x] Make room access checks identity-safe: expulsion records apply only to the exact room instance, group-only access requires a live shared group, and dangling-room timestamps use UTC. Logout and dangling cleanup now close rooms outside the outer world lock and observe notification promises through ChatManager.Sink.

- [x] Prevent World.AddUserRoom from silently replacing a registered room with the same identifier; duplicate registrations are rejected without orphaning the existing lobby. Expulsion expiry now uses UTC timestamps and removes empty per-account cache buckets to prevent unbounded key retention.

- [x] Make user-room removal reference-safe for lifecycle operations: closing an old room instance can no longer remove a newer room registered under the same identifier. Keep the identifier-only overload for legacy call sites; the close path now uses the identity-aware overload.

- [x] Fail closed on conflicting room/lobby associations during lobby lookup: reconcile only live matching objects, reject a second live lobby for one room, clear stale room references, and make LobbyJoin reject a null result rather than proceeding to access checks.

- [x] Normalize lobby membership mutations: adding a player first removes any duplicate references, while removal clears every occurrence; null handles are ignored. This keeps the legacy List-backed membership model set-like across repeated join/leave and cleanup paths.

- [x] Make lobby logout cleanup snapshot-safe: ignore malformed logout events, capture the departing player's exact lobby under the world lock, and dispatch the leave operation after releasing the lock; reject null player/lobby access checks.

- [x] Version lobby membership transitions and snapshot leave recipients atomically: a delayed leave completion cannot send an obsolete JoinedLobby response after a later join/leave cycle, and players joining after the departure are excluded from the old leave notification.

- [x] Store lobby transition versions with weak PlayerHandle keys so the stale-completion guard does not itself retain disconnected player objects; version access remains serialized by the world lock.

- [x] Invalidate lobby leave generations when room closure or player expulsion detaches members, preventing delayed leave completions from sending stale out-of-lobby responses after those external transitions.

- [x] Close user rooms atomically with lobby membership cleanup: detach occupants and clear CurrentLobby before notifying clients, including management-triggered closure; expulsion now revalidates room/lobby identity and performs socket writes after releasing the world lock.

- [x] Preserve login-time private-group publication: allow the newly initialized group to pass identity validation before the player is inserted into the world registry; make group lookup tolerate the logout transition's temporary null group, and observe lifecycle notification promises through ChatManager.Sink.

- [x] Make lobby leave idempotent and identity-safe: stale leave events cannot clear a player's newer lobby or remove a replacement lobby with the same identifier; only emit the out-of-lobby response when the player remains outside a lobby.
- [x] Detach logged-off players from groups without allocating unreachable private groups or sending responses to disconnected clients.

- [x] Revalidate group identity at join time, normalize membership to prevent duplicate entries, and move group notification socket writes outside the world lock for both join and leave operations.

- [x] Make group membership mutations remove all duplicate entries for a character identity; reject delayed join/leave requests after logout and always run the locked logout detach path.

- [x] Version group membership responses: delayed MyGroup/GroupList replies are suppressed after a newer join/leave transition, and private-group leave replies are sent only while that private group remains current.
- [x] Make permanent-room reload updates identity-checked under the world lock; close stale permanent rooms through the normal lifecycle boundary so notifications are not initiated while an outer world lock is held.
- [x] Make dangling-room expiry and closure one world-locked transition, preventing a delayed cleanup pass from closing a room after its owner has returned.

- [x] Revalidate lobby access and world-object identity during join processing; reject stale room/lobby references, make same-lobby joins idempotent, and prevent duplicate player entries before notification snapshots. Build and runtime validation remain deferred to the planned test phase.

- [x] Make the paid room-priority operation revalidate the current room and serialize the currency debit with its priority-state transition under the world lock; stale/duplicate requests no longer charge for an already-prioritized or replaced room. Build and runtime validation remain deferred to the planned test phase.

- [x] Apply a per-connection token bucket to incoming gameplay event frames (120-event burst, refilling at 20 events/second); reject over-limit streams while leaving Ping frames exempt. Build and runtime validation remain deferred to the planned test phase.

**Roadmap version:** 2.0  
**Status:** Management web backend implemented in source on `feature/chat-runtime-reliability` (loopback-only, read-only, port 8050; build/runtime validation deliberately deferred); Windows .NET 8 build PASS; owner LegacyAssemblyTest PASS; owner main-server startup PASS; owner loopback smoke test PASS (3/3); owner MariaDB adapter/service harness PASS (47/47); Windows CI run #145 PASS at `268eb9a2df1bd9e80b079515b865e8583887f3b1`. The disposable main-process LoginServer/MariaDB integration probe builds successfully but still awaits owner execution; CoreServer client login and two-client protocol compatibility remain pending  
**Legacy baseline:** `master` at `e6afef4a49666d6c45630d3844a96dbb2328d414`  
**Active development branch:** `feature/chat-runtime-reliability` (PR #3 into `recovery/direct-net8-mariadb`)  
**Server OS:** Windows only  
**Project owner/operator:** FORME-TEAMS

- [x] Propagate CIO input-stream reactor failures to subscribers so connection handlers can complete cleanup instead of waiting indefinitely.

- [x] Dispose the per-connection CIO input-stream wait handle when the stream exits, including exceptional reactor termination.
- [x] Serialize CIO listener bind, accept-loop socket capture, and stop so a concurrent startup/shutdown cannot leak a listening socket.
- [x] Propagate unexpected CIO listener accept-reactor failures to incoming-connection subscribers instead of leaving the multi-promise pending indefinitely.
- [x] Redact exception messages from CIO accept-loop and reactor-thread diagnostics while preserving the original exception on rejected promises for callers.
- [x] Redact exception messages from Promise callback-failure and duplicate-rejection diagnostics; rejection objects remain unchanged for subscribers.
## Approved architecture (2026-12-14)

| Decision | Approved choice | Notes |
|---|---|---|
| Server runtime | .NET 8 | Explicit owner choice. .NET 8 reached end of support on 2026-11-10; it receives no further security servicing. This is an accepted development constraint for now, not a claim that it is currently supported. Revisit before any public/production launch. |
| Database | MariaDB | Replace SQLite as the primary runtime store after schema and migration tests. |
| Migration approach | Direct modernization of the existing Pepperspray server project | Keep existing source, namespaces, service boundaries and protocol behaviour; incrementally convert the current project rather than building a parallel clean-room server. |
| Operating system | Windows only | Development, restore, build, testing, hosting and operations remain Windows-only. |
| Socket.IO proxy | Keep existing Node.js proxy initially | Modernize separately after backend compatibility is stable. |
| Legacy game plugin | Keep isolated for now | Its .NET Framework 4.0 target and game-specific dependencies are not automatically part of the .NET 8 server migration. |
| Client strategy | Preserve original protocol compatibility first | A standalone client remains a later workstream; do not assume official client binaries may be redistributed. |

The .NET 8 decision is recorded as requested. Microsoft lists .NET 8 end of support as 2026-11-10; no security updates are provided after that date. Before exposing the service publicly or declaring production readiness, the owner must explicitly revisit moving to a currently supported LTS runtime. See the [official .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy).

## Platform policy

Windows is the only supported operating system for server development, dependency restoration, compilation, testing, hosting and production operation. Windows 10/11 is the initial development/test environment; a Windows Server release will be selected for permanent hosting after the first successful startup and compatibility checks. macOS, Linux and WSL are not supported server environments and will not be maintained as deployment targets.

All server setup scripts, launch instructions, operational runbooks and future deployment automation must target Windows PowerShell and Windows-native tooling.

## Mission

Modernize the existing Pepperspray codebase directly while preserving its useful social/gameplay functionality and client wire protocol. Replace obsolete infrastructure in controlled steps, prove each change with Windows builds and tests, and avoid a clean-room rewrite that discards known legacy behaviour.

## Working principles

1. Preserve the legacy source and baseline commit. Do not rewrite history or make experimental changes on `master`.
2. Work in short, reviewable branches and commits.
3. Keep the existing server source as the starting point; refactor in place and preserve public/internal behaviour where it is part of the client/server contract.
4. Distinguish source inspection from a successful build, and a successful build from a successful runtime test.
5. Never commit credentials, private tokens, mail passwords, production database files, or private client/game binaries.
6. Keep the initial server private and isolated. Do not expose an unverified legacy service to the public Internet.
7. Verify rights and licences for the server source, client, plugins, and third-party binaries before redistribution or public operation.
8. Record every test with environment, steps, expected result, actual result, and logs with secrets redacted.
9. Keep the server platform Windows-only; do not add or maintain macOS/Linux deployment paths.
10. Preserve protocol message names, serialization, version negotiation and sequencing until compatibility tests prove a deliberate change is safe.
11. Keep SQLite data and a tested export path available until MariaDB parity and migration validation are complete; never discard the only copy of user data.
12. Treat .NET 8 end-of-support as an explicit production risk; revisit runtime support before public release.

## Current source facts that shape the migration

- The main server is an old-style C# project targeting .NET Framework 4.6.1, with explicit `<Compile>` and `<Reference>` entries and a legacy `packages.config`.
- The main server's Debug configuration currently targets x86.
- The main server uses a custom in-repository SQLite implementation and a `Database` / `DatabaseConnection` wrapper. The database creates tables for `Character`, `User`, `PhotoSlot`, `FriendLiaison`, `Gift`, `OfflineMessage` and `BlacklistRecord`.
- The main project contains machine-specific references for `Spike.Runtime.dll`, `ThreeDXChat.Networking.dll` and `UnityEngine.dll`. The `Spike.Runtime.dll` path is outside the repository and the binary is not in the tracked source tree. There are also tracked copies of some game-related DLLs; their origin, use and redistribution rights must be verified before depending on or publishing them.
- The REST API currently uses WatsonWebserver 2.1.7 and HttpMultipartParser. The Socket.IO proxy is a separate Node.js project.
- The plugin project targets .NET Framework 4.0 and contains machine-specific game DLL paths. Do not force it into the .NET 8 server project.

## Phases and exit criteria

| Phase | Scope | Estimate | Exit criteria |
|---|---|---:|---|
| 0. Recovery foundation | Branching, Windows scripts, initial audit, status and test log | Complete for initial scope | Legacy baseline preserved; Windows setup scripts and CI checks exist |
| 1. Windows environment and dependency baseline | Confirm installed .NET 8 SDK/runtime and MariaDB; finish recording Windows edition/build, Build Tools/NuGet and Node/npm; classify package and external DLL blockers | In progress | .NET 8.0.428/8.0.34 and MariaDB 10.11.16 verified; database `pepperspray_dev` and LifeGold table DDL permissions verified; remaining tool versions and DLL audit open |
| 2. Direct .NET 8 project conversion | Convert the existing main server project to SDK-style `net8.0`; move from `packages.config` to `PackageReference`; remove stale framework references and resolve real source dependencies without fabricating proprietary DLLs | 1–3 weeks | Main server compiles on Windows or remaining compiler blockers are precisely isolated; baseline protocol tests are in place |
| 3. MariaDB persistence adapter | Validate the new CRUD adapter, then replace SQLite behind the existing database service contract; verify full CRUD parity, transactions and restart persistence | 2–4 weeks | Connectivity smoke test PASS; adapter source and isolated temporary-table CRUD harness committed; adapter test/build and main server wiring remain open |
| 4. Configuration, REST and listener compatibility | Port configuration loading, HTTP endpoints and existing TCP listener behaviour; replace incompatible server packages only where required | 2–4 weeks | Login, REST and chat listeners start locally; request/response contract tests pass |
| 5. First private server startup | Run the converted server and Node proxy on Windows with MariaDB; add health checks and useful redacted logs | 1–2 weeks | Clean local start/stop/restart; database connectivity and health checks pass |
| 6. Client protocol compatibility | Verify protocol/version negotiation, login, reconnect, character load, room entry and chat using an authorized compatible client or a controlled test harness | 2–6 weeks | Repeatable end-to-end test passes, or exact incompatibilities are documented |
| 7. Feature recovery | Validate characters, rooms, chat, friends, groups, gifts, photos, worlds, messages, moderation and economy | 4–8 weeks | Feature matrix marks each feature pass, partial, blocked or not implemented |
| 8. Security and reliability | Replace weak password/token handling with a compatibility-aware migration; input validation; TCP framing; rate limits; backups; error handling and monitoring | 3–5 weeks | Security review and regression tests pass for agreed scope |
| 9. Private Windows deployment | Windows Server host, firewall, TLS/reverse proxy where compatible, monitoring, backups and recovery runbook | 1–3 weeks | Private beta environment can be deployed and restored |
| 10. Standalone client | Independent client, launcher, avatar/world systems, multiplayer and social features | Separate estimate after requirements and asset-rights review | Independent client connects to the Remastered backend |

Estimates are planning ranges for one owner working with ChatGPT, not guarantees. They depend on resolving the missing runtime/game assemblies, legacy protocol details and database migration. They should be revised after the first .NET 8 build.

## Migration strategy — direct, incremental

1. Preserve the existing source tree and service/domain classes; do not create a second server implementation.
2. Convert only the main server project first. Keep the game plugin and Node proxy separate.
3. Establish an exact list of referenced assemblies actually used by source. Remove an unresolved reference only after proving it is unused; otherwise identify its legitimate source or replace its functionality deliberately.
4. Convert the main project file to SDK-style and migrate package declarations to `PackageReference`. Resolve compiler errors in small groups.
5. Keep network protocol serializers, message names and login/version negotiation unchanged during the initial runtime conversion.
6. Replace the storage implementation behind the existing database service boundary. Use MariaDB migrations and a temporary SQLite import/export path; do not rewrite every feature service at once.
7. Test each persistence operation and feature against the legacy behaviour before removing SQLite compatibility code.
8. Keep the Node Socket.IO proxy unchanged until the backend endpoints and framing are proven compatible.

## First playable milestone

- main server and proxy run in a private Windows test environment;
- MariaDB accepts the server connection;
- a test account authenticates;
- a character loads;
- two authorized test clients or protocol harnesses enter the same room;
- both receive presence/movement events if supported by the legacy protocol;
- chat messages are delivered;
- data survives a server restart;
- logs contain no passwords, password hashes, session tokens or other secrets.

If the original client cannot lawfully or technically be used, use a minimal protocol test harness or a new client adapter, without bypassing official access controls.

## Definition of done for each task

A task is complete only when:
- the code/documentation change is committed;
- the exact test command or manual steps are recorded;
- the expected and actual results are recorded;
- unresolved issues are linked;
- no secrets or unlicensed binaries have been added.

## Malformed frame connection handling — 2026-12-21

- [x] A protocol deserialization/framing failure now rejects the EventStream promise with an `InvalidDataException` instead of silently clearing the buffer and continuing on the same connection.
- [x] The malformed input buffer is cleared before the stream is rejected.
- [ ] Runtime behaviour and malformed-frame regression tests remain deferred to the dedicated test phase.

## Protocol parser hardening — 2026-12-21

- [x] `Parser.ParseMessage` rejects invalid input-buffer references before invoking the legacy TCP framing parser.
- [x] Deserialized network payload metadata is checked for null data and invalid size bounds before binary object reading.
- [x] BinaryReader and its MemoryStream are disposed deterministically after each complete frame.
- [x] Empty or missing event names are treated as non-dispatchable frames; wire message names and serialization remain unchanged.
- [ ] Build and malformed-frame regression tests remain deferred to the owner's requested test phase.

## Current next action — Sprint 3: first private runtime validation

The .NET 8 server project, MariaDB adapter harness and expanded main-process login integration harness build on Windows CI. Latest code-validation run [49559076242](https://github.com/FORME-TEAMS/pepperspray/actions/runs/49559076242) for commit `268eb9a2df1bd9e80b079515b865e8583887f3b1` passed every step in the `build-server` job: PowerShell syntax, authentication-log secret checks, .NET 8 restore/build, MariaDB adapter harness build, main-process login harness build, seven protocol redaction assertions, and the legacy assembly binding/binary-serialization probe. This is build/static-test evidence only; CI does not connect to the owner's MariaDB or run the live login handshake.

1. [ ] On the owner's Windows machine, confirm the checkout is `feature/chat-runtime-reliability`, working tree is clean, and `git rev-parse HEAD` equals the tested commit (or record the newer commit).
2. [ ] Run `dotnet --version` from the repository root; confirm SDK `8.0.428`.
3. [ ] Run `recovery/scripts/Invoke-Preflight.ps1`; record Windows edition/build, MSBuild, NuGet, Node/npm versions and classify missing references. Do not fetch arbitrary DLLs.
4. [ ] Review/initialize `peppersprayData/configuration.xml`; keep Chat/REST/Login bound to `127.0.0.1`.
5. [ ] Set MariaDB connection values only in the launching PowerShell process. Enter the password without echoing it; never commit or paste it.
6. [x] Run `recovery/scripts/Start-Pepperspray.ps1 -Configuration Debug`; owner output confirms Chat, REST and Login bound to loopback. Clean shutdown remains pending.
7. [x] In a second PowerShell window, run `recovery/scripts/Test-PeppersprayLocal.ps1`; owner output confirms Chat/Login TCP and REST `/health` HTTP 200/body `ok`.
8. [~] MariaDB adapter/service harness now passes 47/47 checks (4 Database.Read/Write lifecycle/concurrency probes plus 43 legacy CRUD assertions) against seven connection-local temporary tables. Run `tools/Pepperspray.LoginIntegrationTest` against the already-running main server. The harness now checks valid login/token persistence, wrong-password rejection (`answer=fail`), unsupported protocol rejection (`answer=expired`), and that rejected attempts do not change the stored token/LastSeenAt; restart persistence remains open.
9. [ ] After the main-process login probe passes, add authorized two-client protocol tests: CoreServer login, reconnect, room join/leave, group membership and chat/event delivery. Capture exact legacy request/response payloads and compare without changing message names or serialization.
10. [ ] Only after listener and DB startup pass, start the unchanged Socket.IO proxy loopback-only and verify its upstream connection.
11. [ ] Update `docs/TEST_RESULTS.md` with machine, commit, commands, expected/actual results and redacted logs. Mark each gate separately; do not infer client compatibility from `/health`.

**Current exit gate:** run `dotnet run --project .\tools\Pepperspray.LoginIntegrationTest\Pepperspray.LoginIntegrationTest.csproj` while the Debug server is running. This probe creates a random disposable account in `pepperspray_dev`, sends the legacy LoginServer `addr` and `login request` JSON events, verifies `answer=ok` and persisted token rotation/LastSeenAt, then checks `answer=fail` for a wrong password and `answer=expired` for an unsupported protocol. It also confirms rejected attempts do not mutate the valid session state, then deletes the test row. Keep the server loopback-only. The 3/3 listener smoke test and 47/47 adapter/service harness are already PASS. Restart persistence, CoreServer player authentication, and two-client room/chat compatibility remain open.

Do not claim a successful build, MariaDB process connection, server startup, login, room/chat behaviour or client compatibility until its corresponding test has actually passed.


## Management web backend — implementation increment

The main process now starts a separate ASP.NET Core management host on `http://127.0.0.1:8050`. It is independent of the legacy REST API port and does not change game-protocol messages or existing REST routes.

Initial backend surface:
- `GET /` — temporary neutral placeholder page; final visual design is intentionally deferred until the owner supplies it.
- `GET /health` — management-host liveness response.
- `GET /api/status` — read-only process diagnostics: process ID, runtime version, start time, uptime, working set, managed memory and CPU time.
- Kestrel binds explicitly to IPv4 loopback; a request-level loopback check rejects non-local clients.
- Responses include no-store and baseline browser security headers.
- No mutating/admin endpoints, player data, credentials, session tokens or database secrets are exposed by this first increment.

**Validation state:** source implementation only. No build, startup, HTTP or security test has been run for this increment, per the current development instruction to finish module implementation before the consolidated test phase. Coordinated graceful shutdown, authenticated administrative actions, live player/room metrics, MariaDB diagnostics and the supplied final UI design remain open work.


### Management web — live world read models

The local management backend now also exposes read-only JSON snapshots:
- `GET /api/world` — online player, active room, lobby and group counts.
- `GET /api/players` — character ID/name, current lobby and group ID; session tokens and account credentials are never included.
- `GET /api/rooms` — room identifier/name, owner, access mode, online count and persistence flags.

The snapshots are created under the ChatManager world lock. All routes remain loopback-only and GET-only. These are management read models, not new game-protocol or legacy REST endpoints.

### Authentication log hardening

Removed the session token from the CoreServer character-login exception log. The diagnostic retains the character name and exception while avoiding credential/session material. This is a source change only; the log-redaction regression checks are deferred to the consolidated test phase.


### Management web — MariaDB diagnostics

Added `GET /api/database` to perform a read-only `SELECT 1` connectivity probe against the configured MariaDB connection. The response reports connected/unavailable state, elapsed milliseconds, timestamp and (on failure) exception type only. It never returns connection strings, usernames, passwords or raw exception messages. The route remains local-only. This is source implementation only; connectivity and timeout behaviour are deferred to the consolidated test phase.


### Management web — safe configuration view

Added `GET /api/config` for non-secret operational settings: listener bind addresses/ports, sign-up switch, inactivity timeout, photo limits/slots, currency enabled state and chat intervals. Mail credentials, reCAPTCHA secrets, token salts and passwords are explicitly excluded. This is a read-only local endpoint; no configuration mutation/reload API is exposed yet. Validation is deferred to the consolidated test phase.


### Management web — accounts, characters and sessions

Added read-only local management endpoints:
- `GET /api/sessions` — live sessions with account/character identifiers, connection time, session age, idle duration, current lobby and group. Session tokens, remote IP addresses and socket internals are excluded.
- `GET /api/accounts?limit=50` — bounded account listing (limit clamped to 1–100) with username, status, admin flags, currency and activity timestamps.
- `GET /api/accounts/{accountId}` — one account summary plus its character summaries.

The MariaDB adapter uses dedicated management projections. The account list/detail queries select empty constants instead of password-hash/token columns; character management projections do not select appearance or private profile JSON. The endpoints are read-only and remain bound to loopback. Account mutation, ban/suspension, password reset and currency changes are intentionally not exposed until management authentication and audit logging are implemented.

**Validation state:** source implementation only. Build, route binding, SQL compatibility, pagination and runtime behaviour are deferred to the consolidated test phase.


### Management API authentication boundary

Added token authentication for every management API route except the intentionally minimal `GET /api/status` process probe. `GET /health` remains a local liveness check. Protected endpoints require `X-Management-Token`, compared using a fixed-time byte comparison. The token is read from `PEPPERSPRAY_MANAGEMENT_TOKEN`; it must contain at least 32 characters. If it is absent or too short, protected routes fail closed with HTTP 503 rather than silently exposing account/session data. Invalid or missing tokens receive HTTP 401. The token is never included in responses or logs.

This increment does not yet add browser login/session cookies, CSRF-protected write operations, role separation or admin action audit records. All current management routes remain GET-only. Validation is deferred to the consolidated test phase.


### Management web — first audited player operation

Added authenticated `POST /api/players/{characterId}/disconnect`. The endpoint accepts an optional reason (maximum 200 characters), locates the active player under the ChatManager lock, and uses the existing `KickPlayer` lifecycle so normal offline events and socket termination are preserved. It does not modify account credentials or persistent character records.

Every accepted request writes append-only JSONL audit records under `peppersprayData/management/audit.jsonl`, recording UTC time, action, target character ID, reason, outcome and a non-secret actor label. The management token itself is never recorded. Audit writing occurs before the disconnect attempt; if the audit file cannot be written, the request fails before the player operation. The endpoint is protected by the management-token middleware and remains loopback-only.

**Validation state:** source implementation only. Audit file permissions/rotation, request binding, disconnect lifecycle and concurrent duplicate requests remain to be verified in the consolidated test phase.


The player-disconnect implementation was tightened to reserve a target under the world lock, then execute offline event listeners and persistence outside that lock. A per-character in-flight set rejects concurrent duplicate disconnect requests without holding the world lock across database writes.


### Management web — audit viewer and bounded retention

Added authenticated `GET /api/audit?limit=100`, returning the most recent 1–200 valid JSONL audit entries. The reader uses a bounded in-memory queue and ignores a malformed/partially written line rather than failing the whole view. Audit files now rotate at 10 MiB, retaining up to five numbered backups. This bounds disk growth while preserving recent history. No arbitrary path or file selection is accepted from HTTP input.


A source review removed nonstandard `uint` route constraints from the minimal-API route templates. The handlers retain strongly typed `uint` parameters, while ASP.NET Core performs normal route-value binding. This avoids depending on a route constraint that is not part of the standard constraint set.


### Management web — room and group inspection

Added authenticated read-only detail endpoints:
- `GET /api/rooms/{identifier}` — room ownership, access mode, online count, persistence flags, moderation settings, slowmode, mute state and limited metadata. Radio URL, room prompt and moderator names are not returned.
- `GET /api/groups` — active groups and their online character members.
- `GET /api/groups/{groupId}` — one active group with member IDs, names and current lobby.

All snapshots are captured while holding the ChatManager world lock. No room or group mutation is exposed in this increment. Validation remains pending the consolidated build and runtime test pass.


### Management web — live listener probes

Added authenticated `GET /api/services`. It performs parallel TCP connection probes against the configured Chat, Login and REST listener addresses/ports. Each probe has a one-second timeout and returns only service name, configured endpoint, listening/unavailable/timeout state, elapsed milliseconds and a safe socket error code/type. No exception message or credentials are exposed. These probes confirm TCP accept readiness, not application-level protocol correctness; full protocol checks remain part of the final integration phase.

The management server class summary was also corrected to reflect its current audited administrative operation rather than describing the entire surface as read-only.


### Management web — individual online player inspection

Added authenticated `GET /api/players/{characterId}` for a single currently connected character. It returns character/account identity, non-secret account status, connection time and age, lobby and group summary. It returns 404 when the character is not online. Password hashes, session tokens, connection endpoint/IP, private appearance and profile payloads are excluded.


### Management web — audited account currency adjustment

Added authenticated `POST /api/accounts/{accountId}/currency`:
- Accepts a signed `delta` (positive grant, negative deduction) and a required reason.
- Restricts each operation to at most 1,000,000,000 units in either direction and rejects zero.
- Writes a pending audit record before touching the database; if the audit write fails, the operation is not attempted.
- Uses the MariaDB write transaction and `SELECT Currency ... FOR UPDATE`; only the currency column is read, and only that column is updated.
- Rejects underflow/overflow and missing accounts; returns the new balance on success.
- Does not load password hashes or session tokens for this operation.

This is source implementation only. Build, MariaDB transaction behaviour, concurrent adjustment handling, and HTTP authorization/error paths remain untested pending the consolidated test phase.


### Management API reference

Added docs/MANAGEMENT_API.md as the working contract for the port 8050 backend: loopback policy, token handling, current routes, safe data omissions, audited currency adjustment and player disconnect, and copy-ready PowerShell request examples. This is an interim API contract; the owner-provided visual design and final operator manual remain outstanding.


### Management audit viewer — rotation-aware history

Corrected `GET /api/audit` so it no longer reads only the active JSONL file. It now walks the five retained rotated files from oldest to newest, then the active file, and returns the globally newest bounded set of valid records. Malformed/incomplete lines remain ignored. The API reference now documents that the viewer includes retained backups. This change is source-reviewed only; rotation boundary and multi-file ordering tests are pending.


### Management audit rotation test harness

Added `tools/Pepperspray.ManagementAuditTest`, a standalone Windows .NET 8 harness linked directly to the production audit implementation. It covers JSONL reading, rotation at the configured size threshold, merging active and rotated history, globally newest limit behaviour, malformed-line tolerance, and backup-only reads. The audit reader was also corrected so it does not return early merely because the active file is absent while retained backups still exist.

The harness has been authored but deliberately not executed; it will be included in the consolidated test stage.


### Management web — audited room closure

Added `POST /api/rooms/{identifier}/close` for non-permanent user rooms. It validates the identifier and required reason, writes the pending audit record before action, and delegates to the existing `UserRoomService.CloseRoom` lifecycle so the normal room-closed notification is sent. Permanent configuration-owned rooms are deliberately protected and return HTTP 409; missing rooms return 404. The lookup and close are initiated under the ChatManager world lock, and the asynchronous notification promise is observed through the existing rejection handler.

This is source implementation only. Runtime room occupant notification, concurrent room deletion/recreation, and audit/API response behaviour remain untested pending the consolidated test stage.


Room-close concurrency review: the management-specific close path now performs lookup, permanent-room protection, occupant snapshot and removal atomically under the world lock, then sends notifications after releasing that lock. This avoids holding the world lock while socket writes are initiated and avoids a stale lookup/remove race.


### Management web — audited group member removal

Added `POST /api/groups/{groupId}/members/{characterId}/remove`. The operation validates the group/member identifiers and a required 3–200 character reason, records a pending audit entry before mutation, verifies that the target is online and belongs to the exact group instance, then moves that player into a new private group using the existing `GroupService.JoinGroup` notification flow. This preserves existing client protocol messages and informs both the departing player and remaining group members. Group-not-found and offline-player cases return 404; a membership mismatch returns 409. No direct database or account mutation is performed.

Source implementation only; group lifecycle notifications, race handling, route binding and audit outcomes remain pending consolidated tests.


### Management web — audited room moderation settings

Added `PUT /api/rooms/{identifier}/settings` to explicitly set selected moderation/visibility fields on a non-permanent user room: mute, priority, sex permission, visibility restriction and slowmode interval. At least one field and a 3–200 character reason are required; slowmode is constrained to 0–3600 seconds. Omitted values remain unchanged. The request and completion outcomes are audited, and updates are applied while holding the ChatManager world lock. Permanent configuration-owned rooms are protected. The API contract is documented in `docs/MANAGEMENT_API.md`.

Source implementation only; API binding, live room moderation effects and concurrent chat behaviour remain pending consolidated tests.


### Management host lifecycle — bounded stop and disposal

Integrated `ManagementWebServer.RegisterShutdownHandlers()` into the main process. Ctrl+C and process-exit paths now invoke an idempotent stop routine, await Kestrel shutdown with a five-second bound, log only the exception type on failure, and dispose the host. This closes the management listener cleanly during process termination. The other legacy listeners still lack shared cancellation/disposal contracts; full multi-listener graceful shutdown remains open and is not claimed complete. Source-only change; no build or runtime test executed.


### Management account operations — safe login response status reset

Added `POST /api/accounts/{accountId}/status/reset`. The legacy `User.Status` value is not a canonical account-state flag: LoginService writes it directly to the protocol's `answer=` response and defaults empty values to `ok`. The new operation therefore exposes only a narrow reset to NULL (restoring the default response), not arbitrary status strings or a misleading ban switch. MariaDB locks the account row with `FOR UPDATE`, rejects missing accounts, and protects every account with nonzero AdminFlags, matching the existing in-game player-management restriction. The API requires a 3–200 character reason and writes pending/completion audit records. This does not revoke existing sessions or implement server-side account bans; those remain separate work requiring a dedicated authorization gate. Source-only implementation; no build or tests run.



### TCP listener lifecycle — CoreServer and LoginServer

Added an explicit stop path to the shared CIO TCP listener. Closing the listener socket now releases a pending asynchronous accept; expected disposal/socket exceptions during shutdown are suppressed, the accept loop exits, and unexpected transient accept errors are throttled instead of spinning continuously. CoreServer and LoginServer retain their listener instances and expose idempotent stop calls. The main process requests both stops on Ctrl+C and process exit.

**Scope limitation:** this does not yet coordinate shutdown of the Watson REST listener or provide a single awaited drain for active player/login connections. The management Kestrel host still has its own bounded stop handler. Full multi-listener shutdown remains open until the REST library lifecycle and active connection-drain semantics are verified.

**Validation:** source-only change; no build, unit test, server startup or runtime test executed, per the current instruction to defer testing until module implementation is complete.



### REST listener lifecycle — Watson 2.1.7

The REST listener now retains a synchronized lifecycle state and exposes an idempotent stop method. The method invokes Watson 2.x `Server.Stop()` and reports shutdown failures by exception type only. Startup refuses to create a second server instance or to start after shutdown has been requested. The main process now requests stop for the Watson REST listener alongside CoreServer and LoginServer on Ctrl+C and process exit.

**Scope limitation:** this requests listener shutdown; it does not yet prove that all in-flight HTTP handlers have drained or that Watson has disposed every internal resource. This remains a source-only implementation until the consolidated Windows build and shutdown integration tests are run.

**Validation:** no build, test, server startup or runtime test executed.



### CoreServer authenticated-player shutdown drain

CoreServer shutdown now stops new TCP accepts first, snapshots authenticated players, and routes each through the existing `KickPlayer` / `PlayerLoggedOff` lifecycle. This preserves the established logout event and persistence path instead of removing players directly from the world. The shutdown caller waits up to 12 seconds for those termination promises and logs the remaining operation count if the bound expires. The listener stop is idempotent.

**Scope limitation:** this drain covers authenticated players present in `World.Players`; unauthenticated sockets and LoginServer clients are not yet included. The 12-second bound is a wait limit, not proof that every database or socket operation always completes. Runtime ordering, event persistence and timeout behaviour require the deferred integration test stage.

**Validation:** source-only implementation; no build, unit tests or runtime tests executed.



### LoginServer active-client shutdown

LoginServer now tracks every accepted client socket, including clients that have not authenticated and clients that have not yet supplied a token. Shutdown first closes the registration gate, then stops the TCP accept listener, snapshots and clears the active-client and token lookup collections under the listener lock, and terminates each socket outside the lock. The normal per-client completion path removes both the current token mapping and active-client tracking entry. Repeated stop calls are harmless.

**Scope limitation:** LoginServer clients are closed immediately; there is no protocol-level shutdown notice or graceful response drain. Token lookup is cleared as part of process shutdown, not persisted as session revocation. This does not yet coordinate LoginServer shutdown with every outstanding CoreServer operation.

**Validation:** source-only change. Build, tests and runtime shutdown checks remain deferred.


### LoginServer shutdown race hardening

Token registration now goes through a single lock-protected gate that verifies shutdown has not started and the client is still in the active-client registry. Both normal login and token reconnect use this gate. A login/reconnect command that races shutdown closes its socket instead of repopulating the token lookup after the shutdown snapshot. Outbound token-based emits are rejected once shutdown begins.

**Validation:** static source review only; build/tests/runtime remain deferred.


### CoreServer accepted-connection shutdown

CoreServer now maintains a socket registry independent of the authenticated world-player list. Connections are registered as soon as the accept stream delivers them, and removed when their per-connection stream completes. Shutdown closes the registration gate, stops accepting, runs the existing bounded authenticated-player drain, then closes every remaining tracked socket. This covers unauthenticated and partially initialized connections without changing the game protocol.

**Validation:** source-only review; build/tests/runtime remain deferred.


### Listener startup/shutdown ordering

CoreServer and LoginServer now publish their listener instances under the same lock used by their shutdown gates. If shutdown wins the race, a later Listen call returns without binding. If Listen publishes first, Stop can see and stop that exact listener; a bind racing after Stop is rejected by the stopped CIOListener. This prevents a listener from being assigned or started after the shutdown path has already observed a null reference.


### ChatManager watchdog cancellation

The three ChatManager watchdog loops now wait on a shared shutdown signal instead of uninterruptible Thread.Sleep calls. StopBackgroundWorkers is idempotent and signals the wait handle, allowing player-timeout, expel-record cleanup, and dangling-room cleanup loops to exit promptly rather than waiting up to their normal multi-minute intervals. ChatServerListener requests this stop after closing the accept listener and before draining authenticated players.

**Lifecycle limitation:** the worker threads are signalled but not joined; process-wide thread completion still requires runtime verification and a future coordinated shutdown/join strategy.


### Bounded watchdog thread completion

All three watchdog loops now use the shared interruptible wait signal, including dangling-room cleanup (the remaining uninterruptible sleep has been removed). ChatManager retains each CIOReactor thread handle and, during shutdown, joins the workers against one shared six-second deadline. A maintenance operation that is blocked beyond the deadline is logged and cannot hold process shutdown indefinitely.

**Validation:** source inspection only. Thread completion and blocking database behavior still require runtime verification.


### Coordinated process shutdown

The main process now owns one idempotent shutdown coordinator. It closes the local management HTTP surface first, then stops CoreServer (including watchdog completion and authenticated-player drain), LoginServer, and the REST API. Each step is isolated so an exception in one service does not suppress shutdown requests to later services. The same coordinator runs on Ctrl+C, ProcessExit, and in a finally block if listener startup or the main promise race exits unexpectedly.

**Validation:** source inspection only; no build, test, or runtime shutdown exercise has been run.


### Shutdown ingress ordering correction

The process shutdown coordinator now closes the management web host and REST API first, then stops LoginServer before asking CoreServer to drain authenticated players. This prevents new HTTP/login work from being admitted while existing game sessions are being disconnected through the normal logout and persistence path. Shutdown steps remain individually guarded so a failure in one does not suppress later stop requests. The watchdog threads are joined against a shared six-second deadline; workers that exceed it are logged and do not hold shutdown indefinitely.

**Validation:** source inspection only. Build, automated tests and live shutdown checks remain deferred.


### MariaDB shutdown admission gate

The MariaDB service now checks a shutdown flag while holding its existing reader/writer operation lock. The process coordinator calls `StopAcceptingOperations` only after management, REST, LoginServer and CoreServer have received their stop requests. Acquiring the write lock waits for currently executing read operations and write transactions to leave their connection scopes; after the flag is set, later reads, writes and management health probes fail closed before opening a new connection. The lock itself is deliberately retained so late callers can receive a controlled exception rather than racing a disposed synchronization primitive.

**Scope:** this is an admission gate and in-process operation drain, not forced cancellation of a running SQL command. Existing connector command/connection timeouts remain in effect. Watson in-flight request behaviour and late callbacks still require runtime verification.

**Validation:** source inspection only; no build, automated tests or MariaDB runtime checks were run.


### Bounded MariaDB management health probe

The management database probe now waits at most one second to enter the shared operation lock. If application work currently holds the lock, the endpoint reports `state: busy` instead of queueing behind database traffic. Once admitted, the probe still performs only `SELECT 1`, checks the shutdown gate, and returns no connection details or exception messages. The connector's existing connection and command timeouts remain unchanged.

This bounds lock contention, not total probe duration: connection establishment and SQL execution remain governed by the configured MySqlConnector timeouts. Source-only change; no build or runtime test was run.


### MariaDB ambiguous commit outcome

The write boundary now distinguishes failures while executing the transaction body from failures while confirming COMMIT. If COMMIT throws, the service raises `CommitOutcomeUnknownException` with the original exception as its inner exception and emits a diagnostic containing only the exception type. This is intentionally not an automatic retry signal: if the connection was lost while the acknowledgement was in flight, MariaDB may already have committed the transaction. Replaying a currency change, gift, purchase, or other non-idempotent operation could duplicate its effect.

Failures in the transaction body still attempt rollback and preserve the original exception. A rollback failure is logged separately without replacing that original error.

**Operational limitation:** an unknown commit outcome requires reconciliation using the affected business record or an idempotency key; this change does not add a generic replay or automatic reconciliation mechanism. Source-only change; tests and build remain deferred.


### Management handling of ambiguous database commits

The account login-status reset and currency adjustment routes now catch `Database.CommitOutcomeUnknownException` explicitly. They append an audit completion record with outcome `outcome_unknown` and return HTTP 503 with `state: reconciliation_required` and `automaticRetry: false`. This avoids recording an ambiguous commit as a definite failure and tells an operator not to repeat a non-idempotent currency adjustment blindly.

The response deliberately does not claim that MariaDB rolled back or committed. The audit trail retains the original pending record followed by the explicit unknown outcome. Reconciliation remains an operator workflow; no automatic replay is introduced.

**Validation:** source inspection only; build and tests remain deferred.


### Durable idempotency for management currency adjustments

The local management currency endpoint now requires an `Idempotency-Key` header and stores a SHA-256 digest of that key plus a canonical request-payload digest in MariaDB. The reservation, account balance update, and stored result are committed in one InnoDB transaction. Repeating the same key and payload returns the original balance without applying the delta again; reusing the key for a different account, delta, or reason returns HTTP 409. The raw key is never persisted.

A new migration, `database/migrations/002_management_idempotency.sql`, creates the durable table. It must be applied after migration 001 before the updated currency endpoint can operate. Records currently have no automatic expiry; retention/archival must be designed before adding cleanup, otherwise old retries could become duplicate writes.

This slice covers currency adjustment only. Login-status reset and other management mutations do not yet have idempotency keys. Source changes are committed without running build or tests.


### Idempotency extended to login-status reset

The `POST /api/accounts/{accountId}/status/reset` action now uses the same durable MariaDB idempotency ledger as currency adjustment. The ledger records an operation type, and its payload digest binds the key to the account and normalized reason. The status reset and its completed marker are written in one transaction. Replays return the original successful semantic outcome without repeating the mutation; a key reused across operation types or with changed input is rejected with HTTP 409.

Migration 002 now includes `OperationType` and `ResultState`. Since this migration has not yet been validated/applied in the deployment environment, apply the updated file to a fresh schema before enabling these routes. If an earlier draft of migration 002 has already been applied anywhere, do not rerun it blindly: prepare a forward ALTER migration first.

Currency adjustment and login-status reset now share durable key storage. Other management mutations remain outside this idempotency boundary.


### Management operation outcome lookup

Added protected `GET /api/operations/status`, keyed by the original `Idempotency-Key` header. It returns the committed ledger outcome for currency adjustments and login-status resets, without exposing raw keys or request payloads. A missing row is deliberately not described as proof that an earlier request is no longer in flight; callers must wait for the original request to terminate and then retry with the same key and unchanged payload. A committed pending row is treated as an invariant/reconciliation condition, not an automatic retry signal.


### Management audit completion failure handling

The currency-adjustment and login-status-reset endpoints now distinguish a committed database operation from a failed JSONL completion-audit append. They return an explicit HTTP 503 `operation_completed_audit_write_failed` response containing the known committed/replayed state (and the balance for currency), while logging the audit append exception. The pre-mutation pending audit remains fail-closed so the mutation is not dispatched when its intent record cannot be written.


### Management HTTP resource bounds

The loopback management Kestrel host now caps request bodies at 64 KiB, request-header completion at 10 seconds, and keep-alive at 30 seconds. These limits are applied before endpoint execution and are sized for the existing small administrative JSON payloads. Runtime behaviour and boundary cases remain pending the consolidated Windows test stage.


### MariaDB migration schema selection

Removed the hard-coded `USE pepperspray_dev` statements from migrations 001 and 002. The operator now selects the target schema through the MariaDB client invocation, and the documentation explicitly requires that schema to match `PEPPERSPRAY_DB_NAME` for the running server. The PowerShell instructions apply both migrations in order and stop on a non-zero client exit code. This avoids silently creating or updating the idempotency ledger in a different schema from the runtime database. Existing installations must continue to apply migrations only after reviewing their actual schema and migration history; no automatic migration runner or schema mutation was executed for this source change.


### Read-only MariaDB schema readiness diagnostics

Added authenticated `GET /api/database/schema`. It queries `DATABASE()`, `information_schema.TABLES`, and `information_schema.COLUMNS` through the configured runtime connection and reports missing required legacy tables plus missing management-idempotency columns. It performs no DDL and does not attempt automatic repair. Runtime permissions and output are pending the consolidated Windows test stage.


### MariaDB transactional-engine readiness

Extended the read-only schema diagnostic to report the live server version and storage engine for required tables. `ready` now requires all required tables, all idempotency columns, and InnoDB for every required table. This catches configurations where transaction boundaries would not provide the intended atomicity. No migration or engine conversion is performed automatically.


### MariaDB ledger structural compatibility

Extended the read-only schema diagnostic to compare ManagementIdempotency column types, unsigned/nullability/length/precision and ASCII binary character definitions against migration 002. It also checks the RequestKeyHash primary key and the AccountId/CreatedAtUtc secondary index. The endpoint remains read-only and reports incompatibilities; it never repairs or migrates production data.


### Dependency-injection startup safety

Hardened the shared DI registry so a service is published only after `Inject()` completes successfully. A failed lazy initialization no longer leaves a partially initialized singleton cached; a failed explicit replacement also preserves the previously registered instance. This is a source-level lifecycle hardening change and remains pending Windows build/runtime validation.


### Configuration endpoint validation

Configuration loading now rejects out-of-range listener, cross-origin and SMTP port values before the process proceeds to dependency initialization. Cross-origin port zero remains allowed because the legacy configuration explicitly uses zero to mean no separately configured port. Errors are attributed to the `validation` configuration stage and do not echo credentials.


### Management HTTP startup/shutdown race

Serialized the management Kestrel host startup path with its lifecycle lock. A concurrent Stop request can no longer mark the host stopped between Listen's state check and host startup; Listen now rejects startup after shutdown, rejects duplicate starts under the same lock, and clears/disposes the host if StartAsync fails. This is source-level lifecycle hardening only; no build or runtime test has been run.


### CoreServer accept/shutdown race

Hardened the accepted-connection pipeline against the race where a TCP accept completes just as the CoreServer shutdown gate closes. Connections rejected by the gate are now closed and excluded from PlayerHandle creation, preventing a closed socket from entering the player stream and normal logout path. Cleanup exceptions are logged by type. Accepted connections continue through the existing tracked-connection lifecycle. Source-only change; no build or tests executed.


### MariaDB idempotency index validation

Tightened the read-only schema readiness check to verify that `IX_ManagementIdempotency_AccountCreated` is not unique, matching migration 002's ordinary non-unique `KEY` definition. The check already validates the index's ordered `(AccountId, CreatedAtUtc)` columns; it now also validates `NON_UNIQUE = 1` for every index column. No schema mutation is performed. Source-only change; no build or tests executed.


### CoreServer accepted-socket initialization failure

Added cleanup around `ConnectPlayer` for already-accepted and tracked TCP connections. If `PlayerHandle`/`EventStream` initialization throws, the listener now removes the connection from its active set, attempts to shut down the socket, logs only exception types for cleanup failures, and rethrows the original initialization error so the promise pipeline still reports failure. This prevents a failed initialization from leaving an orphaned socket tracked until process shutdown. Source-only change; no build or tests executed.


### LoginServer accepted-client initialization and shutdown gate

Hardened the accept pipeline so a socket is closed if `Client` construction fails after accept, with cleanup errors logged by exception type while the original initialization error is rethrown. If shutdown wins the race after accept, the client is terminated and the pipeline returns a null sentinel; the following stage now skips `EventStream` command processing entirely. This prevents a shutdown-rejected client from processing login or token commands after termination. Source-only change; build and tests remain deferred.


### Photo upload error classification

Corrected the photo-upload exception boundary: only the explicit oversize condition returns the legacy size-limit response. Authorization and malformed-input failures retain their existing client responses, while unexpected image processing, storage, and database failures are rethrown after request logging instead of being mislabeled as a size-limit rejection. This preserves operational visibility and avoids hiding persistence failures behind a misleading success-shaped protocol response. Source-only change; build and tests remain deferred.


### Bounded world asset uploads

Added a 64 MiB maximum for world asset streams. The storage layer now reads the incoming stream in bounded chunks and aborts before allocating the final byte array or writing a temporary file when the limit is exceeded. The REST endpoint returns HTTP 413 for this specific condition and retains existing authorization/error behavior. This limits secondary memory and disk consumption; it does not replace an upstream HTTP request-body limit because Watson has already materialized the multipart request. Source-only change; build and tests remain deferred.


### REST listener rejected-start cleanup

Closed a narrow startup/shutdown race in the Watson REST listener. If shutdown wins after the Watson server object is constructed but before it is published as the active listener, cleanup is now performed outside the lifecycle lock and guarded independently. A Watson Stop failure is logged by exception type and no longer masks the intended ObjectDisposedException. The listener is not published after the shutdown gate has closed. Source-only change; build and tests remain deferred.


### Top-level process startup failure boundary

Added a process-level exception boundary around initialization and the main runtime. Configuration parsing and dependency-injection failures that occur before listener shutdown coordination now produce a sanitized fatal log entry and exit code 1 instead of escaping as an unhandled exception. The existing listener `try/finally` remains responsible for coordinated shutdown once services have been resolved. No exception messages, configuration values, or credentials are written by this boundary. Source-only change; build and tests remain deferred.


### REST API startup failure cleanup

Wrapped REST route registration and readiness detection in a cleanup boundary. If controller/route setup fails, Watson does not reach listening state within the startup deadline, or shutdown wins during readiness detection, the listener now attempts to stop the created server, clears the published server reference when it still points to that instance, and rethrows the original startup exception. The readiness wait also observes the shutdown gate rather than waiting out the full timeout after a concurrent stop. This is source-level lifecycle hardening; build and tests have not been run.


### Shared photo hash reference safety

Photo cleanup now checks whether a hash is still referenced by any `PhotoSlot` before removing its full-size and thumbnail files. The check is applied both when replacing an uploaded slot and when deleting a slot, so legacy/shared references are not broken by cleanup of another slot. The SQLite and MariaDB persistence implementations expose the same reference query. The database row mutation and reference check are separate operations; this protects existing shared references but is not a general transactional garbage collector for arbitrary concurrent hash reassignment. Source-only change; build and tests remain deferred.


### Photo decoded-image dimension limits

Added a decoded-image safety limit independent of the compressed upload byte limit. Photo storage rejects images with a dimension above 16,384 pixels or more than 40 million total pixels before cloning the decoded source or allocating resized bitmaps. The REST upload route maps this specific invalid-image condition to the existing client failure response. This reduces decompression-bomb-style memory pressure from small but pathologically large image files. Source-only change; build and tests remain deferred.


### Photo download deletion race

Photo downloads no longer perform a separate `File.Exists` check before reading. The handler opens the constrained photo path directly and treats a file or directory disappearing before the open as the existing not-found response. This removes the check-then-open race while allowing unexpected I/O failures to remain visible to the normal error boundary. Source-only change; build and tests remain deferred.


### Single-owner process shutdown registration

Removed the ManagementWebServer's duplicate `Console.CancelKeyPress` and `AppDomain.ProcessExit` subscriptions. The main process coordinator is now the sole owner of process shutdown events and retains the explicit order: Management, REST, Login, Core, then MariaDB admission gate. ManagementWebServer.Stop() remains available as an idempotent step invoked by that coordinator. This avoids redundant event callbacks and keeps the ordered shutdown path authoritative. Source inspection only; build and runtime shutdown validation remain deferred.


### Management host disposal failure isolation

Management host shutdown now catches and logs disposal failures separately from StopAsync failures, while always clearing the published host reference in a nested finally block. Startup-failure cleanup likewise logs a disposal exception without replacing the original startup exception. This keeps cleanup failures from masking the root cause or skipping lifecycle-state cleanup. Source inspection only; build and shutdown/startup fault-injection tests remain deferred.


### Bounded concurrent photo upload work

Added a controller-instance semaphore limiting active photo upload handlers to four. Excess uploads are rejected immediately with HTTP 503 rather than joining an unbounded queue. The permit covers multipart parsing, authorization, image decoding/resizing, file writes and database update, and is released on every return/exception path. Important boundary: Watson has already materialized the incoming HTTP request body before invoking this callback, so this bounds concurrent handler work but does not cap pre-handler request-body memory. Upstream body-size enforcement remains open pending verification of Watson 2.1.7 capabilities. Source-only change; build and tests remain deferred.

### Preserve photo endpoint exception stack traces

Updated the unexpected-error branches in the photo delete and avatar handlers to use a bare rethrow rather than `throw e;`. The request logger still records the failure, but the original exception stack is now preserved for the upstream request error boundary and diagnostics. Client-facing handling for authorization and malformed-input exceptions is unchanged. Source-only change; build and tests remain deferred.

### Make photo-file cleanup distinguish missing files from I/O failures

Removed the `File.Exists` pre-check from the shared photo cleanup helper. On Windows, `File.Exists` can report `false` for access and other I/O errors, which could make a failed cleanup indistinguishable from an already-missing file. Cleanup now calls `File.Delete` directly, treats only `FileNotFoundException` and `DirectoryNotFoundException` as benign races, and logs other failures with the exception type. Cleanup remains best-effort so a post-commit asset cleanup failure does not rewrite the database operation's outcome. Source-only change; build and tests remain deferred.

### Remove authentication token from photo-service logs

The photo persistence service previously included the raw session token in a debug log when setting a character photo. Removed the token from the structured log template and arguments while retaining the character, slot, and asset hash context needed for diagnostics. This prevents credentials from being copied into application logs and downstream log aggregation. Source-only change; build and tests remain deferred.

### Redact credentials and request payloads from REST/service logs

Hardened the shared REST exception logger: it no longer records raw query strings or request bodies, which can contain bearer/session tokens, password hashes, CAPTCHA tokens, and profile data. It records the route without its query string, client endpoint, and exception type. Removed raw session-token values from CharacterService debug and warning messages while retaining non-secret character/operation context. The legacy printData parameter remains for call-site compatibility but no longer enables payload logging. Source-only change; build and tests remain deferred.

### Reduce sensitive authentication data in LoginService logs

Authentication logging no longer includes account usernames on login, password-recovery, or signup events. Login failures record the exception type rather than the exception object, avoiding accidental disclosure of provider/database details, and use a bare rethrow to preserve the original stack trace. No password, password hash, generated recovery password, or session token is added to logs. Source-only change; build and tests remain deferred.

### Redact exception details from login and game connection logs

LoginServer connection failures and ChatServer player-login/input-stream failures now log exception type rather than exception objects or exception messages. This avoids copying arbitrary exception text (which may include request or protocol data) into operational logs while preserving endpoint/player context and failure classification. The login rejection log records the reason type instead of exception message text. Source-only change; build and tests remain deferred.

### Keep chat protocol diagnostics free of message contents

Rejected chat-action authentication now records the action name, sender digest and rejection category instead of the raw message. Send-request debug descriptions redact message contents in both Debug and Release builds; this prevents private chat text and user-supplied action arguments from entering debug logs. Source-only change; build and tests remain deferred.

### Reject malformed numeric and login protocol arguments safely

Group-join, friend-request, room-open and character-login parsers now use non-throwing numeric parsing and reject missing/null fields or out-of-range values as malformed requests. This prevents malformed client input from escaping parser methods as FormatException, OverflowException, KeyNotFoundException or null dereferences in the covered paths. Existing valid protocol field names and wire format are unchanged. Source-only change; build and tests remain deferred.

### Enforce the chat protocol buffer limit before allocation

EventStream now checks the accumulated byte count before resizing its sliding buffer. Oversized/incomplete frames are rejected and the buffer is cleared without first allocating beyond the configured 65,534-byte limit. The communication timestamp now advances only after a complete protocol message (including ping) is parsed, so partial-byte traffic does not indefinitely refresh player activity. Source-only change; build and tests remain deferred.

### Reject null and missing chat request payloads

Hardened the lobby-join, room-close, private-message, group/local/world-send and create-lobby request parsers against null message objects, null payloads and missing/null required list elements. Empty room/lobby identifiers are rejected before reaching world lookup or creation. Valid payload conversion and protocol field shapes remain unchanged. Source-only change; build and tests remain deferred.

### Reject queued TCP writes when a socket shuts down

CIOSocket.Shutdown now drains the serialized outgoing-write queue while holding the same lock used by send callbacks, clears the in-progress state, closes the socket, and rejects every pending write promise with ObjectDisposedException. This prevents callers waiting indefinitely on writes that can no longer be sent during an orderly shutdown. The existing send-failure path and wire protocol are unchanged. Source-only change; build and tests remain deferred.

### Keep low-level TCP socket diagnostics free of exception text

CIOSocket now logs exception type names for asynchronous send failures and BeginReceive/EndReceive failures rather than serializing exception objects and their messages. Connection identifiers and failure stage remain available for operations, while arbitrary socket exception text is not copied into logs. Socket failure handling and protocol behavior are unchanged. Source-only change; build and tests remain deferred.

### Bound per-connection outgoing TCP queues

CIOSocket now limits each connection to 256 queued write operations and 1 MiB of unsent payload. Admission checks run under the queue lock and use a subtraction-based byte check to avoid integer overflow. Bytes are accounted down as partial TCP sends complete; draining or shutting down resets the accounting. A write that exceeds the limit is rejected without terminating the connection, while the existing shutdown and send-failure paths still reject all queued writes. This is a per-connection backpressure guard, not a global server bandwidth limit. Source-only change; build and tests remain deferred.

### Bound incoming chat message payload size

All private, group, local and world chat send requests now reject null text and UTF-8 payloads larger than 8 KiB during request validation, before recipient fan-out, offline-message queuing, chat-action dispatch or currency processing. The limit is measured in encoded bytes rather than UTF-16 characters. Existing protocol event names and payload shapes are unchanged. This limit applies to chat-send requests only; other gameplay event payloads remain governed by the protocol frame limit. Source-only change; build and tests remain deferred.

### Harden room radio command arguments and diagnostics

The room radio command now rejects a missing stream argument and rejects empty or over-2-KiB values before changing lobby state or broadcasting. Malformed commands return a resolved no-op instead of throwing from an unchecked array access. Radio stream URLs are no longer written to debug logs because they may contain signed or tokenized query parameters; the get-radio diagnostic also omits the returned URL. Existing stream URL formats and protocol messages are otherwise unchanged. Source-only change; build and tests remain deferred.

### Bound untrusted protocol event names in diagnostics

Protocol event names are supplied by the remote peer. Message diagnostics now replace control characters, cap the displayed name at 64 characters and mark truncation. Parse/validation warning logs use this bounded description instead of logging the raw event name separately. Payload contents remain redacted. This prevents newline injection and oversized log entries without changing protocol parsing or wire compatibility. Source-only change; build and tests remain deferred.

### Apply per-connection gameplay event rate limiting

PlayerHandle now maintains a monotonic-clock token bucket for incoming gameplay events: 60 events/second sustained with a burst allowance of 120. EventDispatcher checks the bucket before request parsing, validation, recipient lookup or service dispatch; excess events are dropped for that connection without logging each rejected frame. PING frames are handled in EventStream and are not charged against the gameplay-event budget. The limiter is per connection and does not change the wire protocol. Source-only change; build and tests remain deferred.

### Make player logout lifecycle idempotent

PlayerHandle now serializes login/logout state transitions under a per-session lock. A logout claims the transition exactly once; concurrent KickPlayer, remote disconnect and stream-completion paths can no longer dispatch duplicate PlayerLoggedOff events or repeat online-time persistence. Termination closes the login transition gate, and a late login completion cannot reactivate a session after termination has begun. Login processing now checks that gate before associating the character or publishing the player as online. Source-only change; build and tests remain deferred.

A follow-up cleanup removes a character from the in-memory logged-character index if the session's login transition loses a race with termination. This prevents a cancelled login from leaving a stale in-memory online character entry.

### Finalize player sessions after remote socket closure

The CoreServer stream completion path now invokes the idempotent PlayerLoggedOff transition even when the TCP peer has already closed the socket. Previously, remote EOF could make IsConnectionAlive false and skip logout persistence and World removal. Socket termination remains conditional on the connection still being alive, and connection tracking is removed afterward. This covers normal EOF and rejected input completion through the same cleanup path. Source-only change; build and tests remain deferred.


### Serialize login publication against logout completion

The player lifecycle now serializes login publication and logout completion under the ChatManager lock. Login publication rechecks the per-session lifecycle state immediately before dispatching the online event and adding the player to World; logout claims its idempotent transition, dispatches the offline event and removes the player while holding the same manager lock. This closes the race where a disconnect could remove a not-yet-published player and a late login continuation could then add that offline player back into World. The per-session lifecycle lock is acquired only while checking or claiming state, and is never held while acquiring the manager lock, preserving a consistent lock order. Source-only change; build and tests remain deferred.


### Prevent stale token association after a cancelled login

Moved token-to-character association into the ChatManager lifecycle critical section and added a second session-state check immediately before association. If remote disconnect or termination wins after the initial MarkLoggedIn call but before publication, the login continuation now removes the character from the in-memory logged-character index and returns without associating the token. If login wins the lock, association and PlayerLoggedIn publication complete before logout can claim the same lifecycle lock. Source-only change; build and tests remain deferred.


### Reject chat login when its login-server token has expired

Made token-to-character association atomic under the LoginServerListener lock and changed it to report whether the token still belongs to a registered client. The chat login flow now fails closed if the login-server client disconnected or its token mapping disappeared before association: it cancels the pending character index entry, runs the normal idempotent player logout transition, and terminates the chat stream instead of silently publishing an unauthenticated player. Source-only change; build and tests remain deferred.


### Make LoginServer token reconnect single-owner and atomic

Token reconnect now inherits the previous client's character association and replaces the token owner in one listener-lock transaction. The superseded socket is terminated after releasing the lock, avoiding a stale second connection continuing to issue commands or race a later registration. Its completion callback remains safe because removal is guarded by client identity. Source-only change; build and tests remain deferred.


### Preserve successful token handoff when old-socket cleanup throws

The token owner is committed before the superseded socket is terminated. Wrapped that cleanup in an exception boundary so an unexpected synchronous close failure is logged without turning the already-completed token handoff into an apparent login failure. The identity-checked completion cleanup still prevents the old client from removing the new owner. Source-only change; build and tests remain deferred.

### Evict deleted characters from the in-memory character index

After the MariaDB transaction successfully removes a character and its dependent photo-slot and liaison records, CharacterService now evicts that character ID from the in-memory logged-character index. This prevents subsequent character lookups from returning a cached object for a record that no longer exists in MariaDB. Cache eviction occurs only after the transaction succeeds, so a failed database deletion does not discard the still-valid cached character. Source-only change; build and tests remain deferred.

### Serialize character deletion against login-cache publication

CharacterService now uses the logged-character cache lock to serialize LoginCharacter cache publication, login cancellation/logout eviction, and the complete character deletion transaction. A concurrent login can no longer repopulate the in-memory cache between a successful MariaDB deletion and cache eviction. The same lock also prevents a login from publishing a cached character while deletion is in progress. Source-only change; build and tests remain deferred.


## Protocol parser regression coverage — 2026-12-23

- Expanded `tools/Pepperspray.ProtocolTest` to compile the production `Parser.cs`, `Message.cs`, and `LegacyAssemblyResolver.cs` directly, using the same app-local legacy networking assemblies as the server.
- Added deterministic checks for production serialize/parse round-trip, event name and payload preservation, exact consumed-frame length, incomplete TCP frame retention, null input, negative offset, and offset beyond the input buffer.
- Existing payload-redaction assertions remain in the same harness.
- Windows CI run [51272600975](https://github.com/FORME-TEAMS/pepperspray/actions/runs/51272600975), run #519, completed successfully for commit `8d54c71253348f68776b09ef35efa54f2180a769`. The `build-server` job executed the expanded protocol harness successfully.


## Administrative currency input hardening — 2026-12-23

- Fixed `/amoney` amount parsing so malformed values and values outside the signed 32-bit range return the command's normal invalid-usage response instead of allowing `Convert.ToInt32` to throw an uncaught `OverflowException`.
- Extracted the side-effect-free `AdminCommandParsing.TryParseInt32` helper and added `tools/Pepperspray.AdminCommandTest` to exercise zero, signed boundaries, whitespace/sign compatibility, positive and negative overflow, malformed input, and missing input.
- Added the helper to the Windows .NET 8 server compile inventory and added build/run steps plus push and pull-request path filters for the test harness.
- Result: source and regression tests added; Windows CI result is pending. No test is marked passed until execution succeeds.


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


## Competitive update review — 3DXChat 3.3 / 3.4 — 2026-12-23

- Added [COMPETITIVE_FEATURE_GAP.md](COMPETITIVE_FEATURE_GAP.md), separating server features from client/rendering/content work and recording source limitations.
- P0 priorities now include full reconnect/resume verification and persistent recent World/Local chat replay. Existing LoginServer token handoff is a foundation, not proof of end-to-end client reconnection.
- Location-load optimization is a measurement task first; the published 2x claim is attributed to avatar-loading optimization and must not be misrepresented as a server-side gain.
- Gift/animation/appearance content in 3.4 is not a reason to alter the server protocol blindly. Keep transactional gift/currency correctness and client-dependent content separate.
- Functional readiness remains approximately 83%; this competitive review changes priorities, not the implementation percentage.

## Cross-platform Pepperspray client and unified game platform — 2026-12-23

**Product direction approved by the owner:** Pepperspray is an independent social 3D platform. It will not depend on the original 3DXChat client, its production servers, private assets, or closed source code. 3DXChat may be used as a feature and quality reference only. Implement original client/server contracts and use properly licensed or original content.

**Platform decision update:** This section supersedes the earlier *client strategy* statement that a standalone client is only a later workstream. It also clarifies the earlier Windows-only platform policy: Windows remains the current server development/hosting target, while the *game client* is to support both Windows and macOS. This does not claim that the server currently runs on macOS. Revisit the server runtime support lifecycle before public production deployment.

### Target architecture

- [ ] Establish a documented, versioned Pepperspray game protocol shared by Windows and macOS clients and the server. Define authentication/session lifecycle, heartbeats, reconnect/resume, room/world transitions, player presence, chat, gameplay events, error codes, compatibility negotiation and payload limits.
- [ ] Keep transport and protocol serialization behind client-side abstractions so the client UI/game layer is not coupled to a particular socket implementation.
- [ ] Use one account identity and authoritative server-side state across both desktop platforms; clients must not become trusted authorities for currency, inventory, permissions, room access or ownership.
- [ ] Keep the existing server services and database as the initial backend foundation; evolve them incrementally rather than creating a parallel server implementation.
- [ ] Define asset delivery, versioning, integrity checks, caching and update manifests for both platforms.
- [ ] Keep platform-specific packaging, filesystem paths, permissions, graphics/input integration and crash reporting isolated behind platform adapters.

### Client workstream — Windows and macOS

- [ ] Select and record the client engine/runtime after a short technical spike covering Windows + Apple Silicon/Intel macOS builds, networking, animation/avatars, asset pipeline, UI, performance, licensing and long-term maintenance. Do not assume the engine until the spike is documented.
- [ ] Create a reproducible Windows client build and a reproducible macOS client build, with shared gameplay code and platform-specific packaging.
- [ ] Implement account login, secure session storage, logout, reconnect and server compatibility negotiation.
- [ ] Implement avatar creation/customization, appearance persistence and asset validation.
- [ ] Implement world/room browser, room entry/exit, spawn and scene loading.
- [ ] Implement player presence, movement/state synchronization, interpolation and disconnect cleanup.
- [ ] Implement private, local, room and world chat with server-side authorization and message limits.
- [ ] Implement emotes/animations and interaction events with server-authoritative validation.
- [ ] Implement accessibility, input remapping, graphics settings and platform-appropriate UI.
- [ ] Implement signed/reliable update delivery and version rollback/recovery.
- [ ] Verify macOS Apple Silicon and Intel support separately where the selected engine/toolchain permits; document minimum OS and hardware requirements.

### Server and protocol workstream

- [ ] Complete the existing server security/reliability audit, including the outstanding HTTP request-body size limit before body materialization, gameplay message validation, protocol serialization and malformed-input handling.
- [ ] Specify and implement a stable protocol contract with explicit versioning and backward-compatibility rules.
- [ ] Verify end-to-end authentication from the game client through LoginServer to ChatServer/CoreServer, including expired tokens, reconnect, duplicate sessions and disconnect races.
- [ ] Verify two or more real clients can join the same room and observe consistent presence, movement/state, chat and room lifecycle.
- [ ] Add persistent recent World/Local chat replay and end-to-end reconnect/resume verification, already identified as P0 in the competitive feature-gap review.
- [ ] Add integration/load tests for concurrent rooms, reconnect storms, malformed frames, rate limits, slow clients and bounded queues.
- [ ] Document deployment, database migrations, backup/restore, monitoring, log redaction and incident recovery.

### Build, QA and release gates

- [ ] Add CI build lanes for the Windows client, macOS client and server; keep platform-specific failures distinguishable.
- [ ] Add protocol contract tests that run against the production serializer/parser and both client implementations.
- [ ] Add automated smoke tests for login, character selection, room entry, two-client presence, chat, reconnect and clean shutdown.
- [ ] Require successful Windows and macOS packaging checks before marking a client milestone complete.
- [ ] Maintain a tested compatibility matrix: client version × protocol version × server version × operating system.
- [ ] Mark roadmap items complete only after the relevant build/test evidence is recorded; source changes alone are not a pass.

### Milestones and completion accounting

1. **M0 — Architecture and protocol baseline:** engine decision, protocol specification, platform support matrix and threat model.
2. **M1 — Cross-platform client shell:** Windows/macOS builds, login screen, settings, secure session handling and connection diagnostics.
3. **M2 — First playable shared room:** character spawn, presence and basic movement/state synchronization between two clients.
4. **M3 — Social foundation:** room browser, room lifecycle, private/local/room/world chat, reconnect and persistent chat replay.
5. **M4 — Avatar and interaction:** customization, appearance persistence, emotes and interaction events.
6. **M5 — Production readiness:** signed installers/updates, performance/load testing, security review, deployment/backup runbooks and release compatibility matrix.

**Status at adoption (2026-12-23):** The server roadmap's latest recorded functional-readiness estimate remains approximately **83% for the existing server workstream**; this is not an overall Pepperspray completion percentage. The cross-platform client workstream is newly approved and has not yet been assessed or implemented in this roadmap update. No Windows/macOS client build, client/server end-to-end test, or release readiness is claimed by this decision. The next implementation step is M0: inspect the actual repository/client assets and server protocol boundaries, then write the engine/protocol decision record before committing to a client framework.

