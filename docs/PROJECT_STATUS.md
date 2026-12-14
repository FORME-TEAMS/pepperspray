# Pepperspray Remastered — Project Status

**Last updated:** 2026-12-14  
**Roadmap:** [ROADMAP.md](ROADMAP.md)  
**Supported server platform:** Windows only  
**Active work branch:** `recovery/phase-0-foundation`  
**Documentation review:** [Draft PR #1](https://github.com/FORME-TEAMS/pepperspray/pull/1)

## Current state

| Area | Status | Evidence / notes |
|---|---|---|
| Legacy repository located | Done | `FORME-TEAMS/pepperspray` |
| Legacy baseline identified | Done | Commit/tree: `e6afef4a49666d6c45630d3844a96dbb2328d414` |
| Windows-only platform decision | Accepted | Windows is the only supported server build/runtime/deployment OS |
| Source tree inventoried at high level | Done | 134 tracked blobs in baseline tree |
| Main server project inspected | Partial | Old-style C# project; targets .NET Framework 4.6.1 |
| Plugin project inspected | Partial | Targets .NET Framework 4.0; contains machine-specific game DLL paths |
| Socket.IO proxy inspected | Partial | Express, Socket.IO 2.2, Winston; tracked npm lockfile v1 |
| Initial static risk audit | Done | See [SERVER_AUDIT.md](SERVER_AUDIT.md); findings still require runtime verification |
| Windows local config template | Added | `recovery/configuration.example.xml`; loopback listeners and disabled sign-up |
| Windows data initializer | Added | `Initialize-PeppersprayData.ps1`; creates runtime directories and a random token salt without overwriting existing config |
| Windows launchers | Added | `Start-Pepperspray.ps1` for the main server and `Start-PeppersprayProxy.ps1` for Socket.IO proxy |
| Secret-log mitigation | Implemented, untested | LoginService and Socket.IO proxy no longer intentionally log password hashes/session tokens/payload contents |
| Runtime data Git exclusions | Added | `peppersprayData/` and proxy log files ignored |
| Read-only Windows preflight script | Added | `Invoke-Preflight.ps1`; checks Windows-only platform, project references and recovery scripts; not yet run on Windows |
| Windows CI validation | Passed | GitHub Actions run #7 on `windows-latest`: PowerShell syntax, config generation/validation and Node syntax passed |
| Windows build | Not run | No successful build result yet |
| Server startup | Not run | No runtime claim can be made |
| Client compatibility | Not tested | Requires authorized client files and controlled test setup |
| Security review | In progress | Targeted logging changes only; legacy MD5/password/token design and other risks remain |

## Verified repository facts

- Repository: `FORME-TEAMS/pepperspray`
- Default branch: `master`
- Baseline commit: `e6afef4a49666d6c45630d3844a96dbb2328d414`
- Top-level solution: `pepperspray.sln`
- Projects: `pepperspray`, `peppersprayPlugin`, `pepperspraySocketIOProxy`
- Main server target framework: .NET Framework 4.6.1
- Plugin target framework: .NET Framework 4.0
- Proxy package manifest: Express `^4.17.1`, Socket.IO `^2.2.0`
- Tracked proxy lockfile: `pepperspraySocketIOProxy/package-lock.json`, lockfile version 1
- Tracked DLLs include `pepperspray/dlls/ThreeDXChat.Networking.dll` and `pepperspray/dlls/UnityEngine.dll`; rights and suitability are not yet established.
- `Spike.Runtime.dll` is referenced by the main project but is not present in the tracked baseline tree.
- The main server requires `peppersprayData/configuration.xml` and `peppersprayData/database/database.sqlite`; the Windows initializer creates the directory and sanitized config, while SQLite is expected to create the database file.
- No Windows build or runtime test has been completed.

## Confirmed work in this documentation branch

- [x] Created isolated branch `recovery/phase-0-foundation` from `master`.
- [x] Added the project landing page, roadmap and architecture decisions.
- [x] Added the initial static server audit and Windows build guide.
- [x] Added the read-only Windows preflight script.
- [x] Added a loopback-only sample configuration.
- [x] Added a PowerShell runtime-data initializer, main server launcher and Socket.IO proxy launcher.
- [x] Redacted sensitive authentication values from the LoginService and Socket.IO proxy logs.
- [x] Excluded runtime configuration, databases and proxy logs from Git.
- [x] Added a Windows GitHub Actions validation workflow; first run passed.
- [x] Added a test-results log and changelog.
- [x] Opened [draft PR #1](https://github.com/FORME-TEAMS/pepperspray/pull/1) for review.
- [ ] Run preflight on the Windows host.
- [ ] Restore NuGet dependencies and identify the missing `Spike.Runtime.dll`.
- [ ] Build the main server project.
- [ ] Install the proxy dependencies on Windows from the tracked lockfile.
- [ ] Start services in an isolated Windows test environment.

## Blockers / risks to resolve

1. The main project references `Spike.Runtime.dll` via a machine-specific path. Its lawful source and availability must be established.
2. The main project also has references to Unity/3DXChat-related assemblies. Their exact required versions and redistribution rights must be checked.
3. The plugin project contains absolute paths under `E:\\Stuff\\...`; these are not portable and require a matching authorized client build if the plugin is needed.
4. The plugin's declared protocol version and the server's configured minimum protocol version differ in the inspected source. Confirm the runtime path and expected client version before changing either.
5. The legacy baseline logs password hashes/session tokens in LoginService and forwards/logs proxy payloads. The recovery branch has targeted redaction changes, but a full log review is still required.
6. Token generation uses `System.Random` and MD5-based construction; password hashing uses MD5. Replace only after the compatibility contract is understood.
7. TCP stream framing between the proxy and server needs a dedicated test; TCP does not preserve application message boundaries.
8. No licence was found in the repository metadata during the initial inspection. Do not assume the code or bundled game-related binaries may be redistributed.
9. GitHub Issues are disabled for this repository. Sprint checklists and progress are tracked in this document and Pull Requests.

## Current sprint

**Sprint 1 — Windows source audit and first reproducible build**

Next tasks:
1. Run `recovery/scripts/Invoke-Preflight.ps1` on Windows and save its output.
2. Run `recovery/scripts/Initialize-PeppersprayData.ps1` and verify the generated local config.
3. Restore NuGet packages.
4. Identify the missing `Spike.Runtime.dll` and verify all external reference provenance.
5. Build `pepperspray/pepperspray.csproj` separately.
6. Run `npm ci` in the proxy folder and record Node/npm versions.
7. Record build output and exact blockers in [TEST_RESULTS.md](TEST_RESULTS.md).

## Update protocol

At the end of each work session, update:
- completed tasks and evidence;
- current blockers;
- changed files and commit SHA;
- tests run and results;
- next 3–5 actions.

Never mark a task done solely because code was written or a checkbox was selected. A build or runtime task requires actual test evidence.
