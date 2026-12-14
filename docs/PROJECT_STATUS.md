# Pepperspray Remastered — Project Status

**Last updated:** 2026-12-14  
**Roadmap:** [ROADMAP.md](ROADMAP.md)  
**Deployment target:** Windows  
**Active work branch:** `recovery/phase-0-foundation`  
**Documentation review:** [Draft PR #1](https://github.com/FORME-TEAMS/pepperspray/pull/1)

## Current state

| Area | Status | Evidence / notes |
|---|---|---|
| Legacy repository located | Done | `FORME-TEAMS/pepperspray` |
| Legacy baseline identified | Done | Commit/tree: `e6afef4a49666d6c45630d3844a96dbb2328d414` |
| Source tree inventoried at high level | Done | 134 tracked blobs in baseline tree |
| Main server project inspected | Partial | Old-style C# project; targets .NET Framework 4.6.1 |
| Plugin project inspected | Partial | Targets .NET Framework 4.0; contains machine-specific game DLL paths |
| Socket.IO proxy inspected | Partial | Express, Socket.IO 2.2, Winston; tracked npm lockfile v1 |
| Initial static risk audit | Done | See [SERVER_AUDIT.md](SERVER_AUDIT.md); findings still require runtime verification |
| Roadmap and decisions documented | Done | [ROADMAP.md](ROADMAP.md), [DECISIONS.md](DECISIONS.md) |
| Windows build instructions drafted | Done | [WINDOWS_BUILD_GUIDE.md](WINDOWS_BUILD_GUIDE.md) |
| Read-only Windows preflight script added | Done | [Invoke-Preflight.ps1](../recovery/scripts/Invoke-Preflight.ps1); not yet run on Windows |
| Test report template created | Done | [TEST_RESULTS.md](TEST_RESULTS.md) |
| Dependency audit | In progress | Package manifest and lockfile inspected; external DLL provenance and availability need checking |
| Configuration/data audit | Partial | Entry point expects `peppersprayData/configuration.xml`; DB path is `peppersprayData/database/database.sqlite`; neither data path is tracked |
| Windows build | Not run | No successful build result yet |
| Server startup | Not run | No runtime claim can be made |
| Client compatibility | Not tested | Requires authorized client files and controlled test setup |
| Security review | Initial findings only | Credential/token logging and legacy token/password primitives require remediation before public exposure |

## Verified repository facts

- Repository: `FORME-TEAMS/pepperspray`
- Default branch: `master`
- Baseline commit: `e6afef4a49666d6c45630d3844a96dbb2328d414`
- Top-level solution: `pepperspray.sln`
- Projects: `pepperspray`, `peppersprayPlugin`, `pepperspraySocketIOProxy`
- Main server target framework: .NET Framework 4.6.1
- Plugin target framework: .NET Framework 4.0
- Proxy package manifest: Express `^4.17.1`, Socket.IO `^2.2.0`, Winston `^3.2.1`
- Tracked proxy lockfile: `pepperspraySocketIOProxy/package-lock.json`, lockfile version 1
- Tracked DLLs include `pepperspray/dlls/ThreeDXChat.Networking.dll` and `pepperspray/dlls/UnityEngine.dll`; rights and suitability are not yet established.
- `Spike.Runtime.dll` is referenced by the main project but is not present in the tracked baseline tree.
- No runtime build or live-client test has been completed.

## Confirmed work in this documentation branch

- [x] Created isolated branch `recovery/phase-0-foundation` from `master`.
- [x] Added the project landing page and roadmap.
- [x] Added the initial static server audit.
- [x] Added Windows build preparation instructions.
- [x] Added a read-only Windows preflight script.
- [x] Recorded architecture decisions.
- [x] Added a test-results log and changelog.
- [x] Opened [draft PR #1](https://github.com/FORME-TEAMS/pepperspray/pull/1) for review.
- [ ] Complete full source and dependency inventory.
- [ ] Prepare Windows build machine.
- [ ] Restore and build the main server.
- [ ] Start services in an isolated test environment.

## Blockers / risks to resolve

1. The main project references `Spike.Runtime.dll` via a machine-specific path. Its lawful source and availability must be established.
2. The main project also has references to Unity/3DXChat-related assemblies. Their exact required versions and redistribution rights must be checked.
3. The plugin project contains absolute paths under `E:\\Stuff\\...`; these are not portable.
4. The plugin's declared protocol version and the server's configured minimum protocol version differ in the inspected source. Confirm the runtime path and expected client version before changing either.
5. Login code logs password hashes and session tokens in several paths. Treat this as a security blocker for any public deployment.
6. Token generation uses `System.Random` and MD5-based construction in the legacy login service. Replace only after the compatibility contract is understood.
7. TCP stream framing between the proxy and server needs a dedicated test; TCP does not preserve application message boundaries.
8. No licence was found in the repository metadata during the initial inspection. Do not assume the code or bundled game-related binaries may be redistributed.
9. GitHub Issues are disabled for this repository (GitHub API returned HTTP 410). Sprint checklists and progress are therefore tracked in this documentation until Issues are enabled or another tracker is selected.

## Current sprint

**Sprint 1 — Complete source audit and prepare Windows build**

Next tasks:
1. Confirm the Windows machine/VM and installed toolchain.
2. Clone the repository and checkout this branch.
3. Run `recovery/scripts/Invoke-Preflight.ps1` and save its output.
4. Inventory all tracked files, references and package manifests.
5. Identify missing external DLLs and their provenance.
6. Restore NuGet dependencies.
7. Build the main server project before attempting the complete Visual Studio solution.
8. Record the first build output and exact errors.

## Update protocol

At the end of each work session, update:
- completed tasks and evidence;
- current blockers;
- changed files and commit SHA;
- tests run and results;
- next 3–5 actions.

Never mark a task done solely because code was written or a checkbox was selected. A build or runtime task requires actual test evidence.
