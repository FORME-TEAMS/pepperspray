# Pepperspray Remastered — Project Status

**Last updated:** 2026-12-14  
**Roadmap:** [ROADMAP.md](ROADMAP.md)  
**Migration plan:** [NET8_MARIADB_MIGRATION.md](NET8_MARIADB_MIGRATION.md)  
**Architecture decisions:** [ARCHITECTURE_DECISIONS.md](ARCHITECTURE_DECISIONS.md)  
**Supported server OS:** Windows only  
**Active work branch:** `recovery/direct-net8-mariadb`  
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
| Owner Windows preflight/config initialization | Passed | User-provided Windows 11 output confirms scripts executed and local config/database directory were created |
| .NET 8 SDK | Owner-reported available | x64 SDK listed by owner; exact `dotnet --info` output not yet logged |
| Visual Studio 2022 Build Tools | Owner-reported available | Exact MSBuild version/toolset report not yet logged in this modernization sprint |
| Git / Python / C++ v143 / Windows SDK / CMake | Owner-reported available | Exact versions not yet recorded |
| MariaDB | Owner-reported working | Version, service name, schema, user and connection test not yet recorded; do not store credentials in Git |
| NuGet restore for legacy solution | Owner-reported partial success | Prior console summary reported 38 packages restored; legacy full-solution restore/build was not yet clean |
| Legacy main server project | Not yet converted | Old-style csproj, .NET Framework 4.6.1, Debug x86, explicit Compile/Reference entries, packages.config |
| Legacy plugin | Isolated / not converted | .NET Framework 4.0; machine-specific game DLL paths |
| Socket.IO proxy | Keep unchanged initially | Separate Node.js project with Express/Socket.IO/Winston and lockfile |
| Main server storage | SQLite currently | Custom in-repository SQLite implementation and Database wrapper |
| MariaDB adapter/schema | Not started | Must be based on actual model classes and all existing database operations |
| Missing external assembly audit | Open blocker | Main csproj includes machine-specific paths for Spike.Runtime, ThreeDXChat.Networking and UnityEngine; Spike.Runtime is not in tracked tree |
| .NET 8 SDK-style project conversion | Not started | This is the next implementation task |
| Main server build on .NET 8 | Not run | No build claim |
| MariaDB connection from server | Not run | No integration claim |
| Server startup / client compatibility | Not run | No runtime claim |
| Security review | In progress | Targeted log redactions exist; weak legacy password/token design and protocol risks remain |

## Verified repository facts

- Top-level solution: `pepperspray.sln`.
- Projects: `pepperspray`, `peppersprayPlugin`, `pepperspraySocketIOProxy`.
- Main server target framework: .NET Framework 4.6.1.
- Main server Debug configuration currently targets x86.
- Plugin target framework: .NET Framework 4.0.
- Main project uses `packages.config` and explicit assembly references.
- Main project references `Spike.Runtime.dll` through a machine-specific path outside the repository. This DLL is not present in the tracked baseline tree.
- Main project contains machine-specific HintPaths for `ThreeDXChat.Networking.dll` and `UnityEngine.dll`, as well as tracked copies under `pepperspray/dlls`. Their usage, origin and redistribution rights require verification.
- Main project REST listener uses WatsonWebserver 2.1.7 and HttpMultipartParser.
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
- [x] Ran preflight and local config initialization on owner's Windows 11 machine.
- [x] Created modernization branch `recovery/direct-net8-mariadb` from the recovery foundation.

## Current blockers / risks

1. .NET 8 is end-of-support as of 2026-11-10; explicit production lifecycle risk.
2. `Spike.Runtime.dll` is missing from the tracked source tree and referenced through a machine-specific path. Verify whether source actually uses it and establish a legitimate source if required.
3. `ThreeDXChat.Networking.dll` and `UnityEngine.dll` references need a source-usage audit and rights/provenance review.
4. The main project is an old-style .NET Framework project. SDK-style conversion may surface API and package incompatibilities.
5. The existing game plugin remains .NET Framework 4.0 and must be kept separate from the server conversion.
6. SQLite data model attributes and custom query helpers need a mapping plan before moving to MariaDB.
7. Preserve the legacy client/server protocol until compatibility tests prove changes safe.
8. TCP stream framing must be tested; TCP does not preserve application message boundaries.
9. Legacy MD5 password/token construction and any remaining secret logging require a compatibility-aware security migration.
10. No licence was found in the repository metadata during initial inspection; do not assume game-related binaries can be redistributed.

## Current sprint

**Sprint 2 — Direct .NET 8 conversion and MariaDB design**

Next tasks:
1. Record `dotnet --info`, `dotnet --list-sdks`, MSBuild version, MariaDB version and Node/npm versions from Windows.
2. Audit all source usage of the unresolved/game-specific DLL references.
3. Inventory package dependencies and .NET Framework-only APIs.
4. Convert the existing main `pepperspray.csproj` to SDK-style `net8.0` and migrate package declarations.
5. Build on Windows and log the first compiler errors; do not suppress unexplained errors.
6. Map existing SQLite model definitions and CRUD methods to a MariaDB schema.
7. Add the MariaDB provider only after the schema and data-access boundary are reviewed.

## Update protocol

At the end of each work session, update completed tasks and evidence, blockers, changed files/commit SHA, tests and next actions. Never mark build or runtime work complete solely because code was written.
