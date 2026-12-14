# Pepperspray Remastered — Project Status

**Last updated:** 2026-12-14  
**Roadmap:** [ROADMAP.md](ROADMAP.md)  
**Deployment target:** Windows  
**Active work branch:** `recovery/phase-0-foundation`

## Current state

| Area | Status | Evidence / notes |
|---|---|---|
| Legacy repository located | Done | `FORME-TEAMS/pepperspray` |
| Legacy baseline identified | Done | Commit/tree: `e6afef4a49666d6c45630d3844a96dbb2328d414` |
| Source tree inventoried at high level | Done | 134 tracked blobs in baseline tree |
| Main server project inspected | Partial | Old-style C# project; targets .NET Framework 4.6.1 |
| Plugin project inspected | Partial | Targets .NET Framework 4.0; contains machine-specific game DLL paths |
| Socket.IO proxy inspected | Partial | Node project; package manifest declares Express, Socket.IO and Winston |
| Dependency audit | In progress | Exact package list recorded in source; external DLLs still need provenance and availability checks |
| Configuration/data audit | Not started | Need locate required runtime configuration and data files |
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
- No runtime build or live-client test has been completed by this project yet.

## Confirmed work in this documentation branch

- [x] Created isolated branch `recovery/phase-0-foundation` from `master`.
- [x] Added the project roadmap.
- [x] Added this project status page.
- [ ] Complete full source and dependency inventory.
- [ ] Prepare Windows build machine.
- [ ] Restore and build the main server.
- [ ] Start services in an isolated test environment.

## Blockers / risks to resolve

1. The main project references `Spike.Runtime.dll` via a machine-specific path. Its lawful source and availability must be established.
2. The main project also has references to Unity/3DXChat-related assemblies. Their exact required versions and redistribution rights must be checked.
3. The plugin project contains absolute paths under `E:\Stuff\...`; these are not portable.
4. The plugin's declared protocol version and the server's configured minimum protocol version differ in the inspected source. Confirm the runtime path and expected client version before changing either.
5. Login code logs password hashes and session tokens in several paths. Treat this as a security blocker for any public deployment.
6. Token generation uses `System.Random` and MD5-based construction in the legacy login service. Replace only after the compatibility contract is understood.
7. TCP stream framing between the proxy and server needs a dedicated test; TCP does not preserve application message boundaries.
8. No licence was found in the repository metadata during the initial inspection. Do not assume the code or bundled game-related binaries may be redistributed.

## Current sprint

**Sprint 0/1 — Source audit and Windows build preparation**

Next tasks:
1. Confirm which Windows machine/VM will be used for building.
2. Clone the repository and checkout this branch.
3. Inventory all tracked files, references and package manifests.
4. Identify missing external DLLs and their provenance.
5. Build the main server project before attempting the complete Visual Studio solution.
6. Record the first build output and exact errors.

## Update protocol

At the end of each work session, update:
- completed tasks and evidence;
- current blockers;
- changed files and commit SHA;
- tests run and results;
- next 3–5 actions.

Never mark a task done solely because code was written or a checkbox was selected. A build or runtime task requires actual test evidence.
