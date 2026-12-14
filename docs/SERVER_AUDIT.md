# Legacy Pepperspray — Initial Server Audit

**Baseline:** `e6afef4a49666d6c45630d3844a96dbb2328d414`  
**Audit type:** Static source inspection with recovery-branch mitigations  
**Build/runtime status:** Not tested  
**Supported server platform:** Windows only

## Repository layout

The solution contains three projects:

| Project | Role inferred from source | Technology |
|---|---|---|
| `pepperspray` | Main server executable: login, REST API, chat, shared services and storage | C# / .NET Framework 4.6.1 |
| `peppersprayPlugin` | Integration plugin for a specific 3DXChat client build | C# / .NET Framework 4.0 |
| `pepperspraySocketIOProxy` | Socket.IO-to-TCP proxy | Node.js; Express, Socket.IO 2.2, Winston |

The main project includes source for:
- Login Server
- REST API controllers for login, characters, friends, gifts, offline messages, photos and worlds
- Chat Server, lobby/room handling and protocol requests
- Shared services, user/character models and SQLite access
- Photo and world storage
- Administrative chat commands and moderation-related functions

This inventory describes source files and declared components, not proven working features.

## Build dependencies and blockers

### Main C# project

- Target framework: .NET Framework 4.6.1.
- Uses a legacy `packages.config` dependency set, including Newtonsoft.Json, Google.Protobuf, Serilog, SQLitePCLRaw, Watson and other packages.
- The project file contains a reference to `Spike.Runtime.dll` through a machine-specific path ending in `usr\local\Spike.Runtime.dll`. This DLL is not present in the tracked baseline tree.
- The project has references to `ThreeDXChat.Networking.dll` and `UnityEngine.dll`; copies are present under `pepperspray/dlls`, but their provenance/licence and suitability for the intended use must be established.
- The project file also contains machine-specific references to Unity/3DXChat assemblies, in addition to the local `dlls` references.
- Package restore and compilation have not yet been tested on Windows.

### Client plugin

- Target framework: .NET Framework 4.0.
- The project file contains absolute references under `E:\Stuff\3DXChat390Original\...` and `E:\Stuff\3DXChat390_EZ\...`.
- These references include `Assembly-CSharp.dll`, `ThreeDXChat.Networking.dll`, `UnityEngine.dll` and `UnityScript.Lang.dll`.
- This indicates a dependency on a particular local client installation/build. It does not provide the original Unity game source.
- Do not replace these files with arbitrary DLLs or redistribute them without rights.

### Socket.IO proxy

- The manifest declares Express `^4.17.1`, Socket.IO `^2.2.0` and Winston `^3.2.1`.
- A `package-lock.json` is tracked; it uses lockfile version 1. Preserve it for the first dependency restoration attempt.
- No Node.js engine constraint is declared in the inspected manifest.
- Runtime version and dependency compatibility must be established on Windows before changing the lockfile.
- The recovery branch now defaults the proxy's TCP and HTTP listeners to loopback and allows explicit Windows environment-variable overrides for controlled LAN testing.
- Proxy logs no longer intentionally write the full forwarded event payload to the log or console.

## Startup topology and runtime inputs

The main entry point `pepperspray/pepperspray.cs`:
- loads `peppersprayData/configuration.xml` relative to the process working directory;
- initializes the Chat Server, REST API and Login Server listeners;
- in Debug builds, overrides the configured listener addresses to `127.0.0.1`.

The database layer opens:
- `peppersprayData/database/database.sqlite`

It creates tables for characters, users, photo slots, friend relationships, gifts, offline messages and blacklist records. The tracked baseline tree does not contain `peppersprayData/configuration.xml` or the database directory/file.

The recovery branch adds:
- `recovery/configuration.example.xml`: a sanitized local-test config with loopback listeners and disabled sign-up;
- `Initialize-PeppersprayData.ps1`: creates the database directory and, only if missing, a configuration with a newly generated random token salt;
- `Start-Pepperspray.ps1`: launches the built executable with the repository root as working directory so legacy relative paths resolve;
- `Start-PeppersprayProxy.ps1`: checks Node.js dependencies and starts the Socket.IO proxy on Windows, defaulting to loopback;
- Git ignore rules for generated runtime data and proxy logs.

These scripts have not yet been executed on the project owner's Windows host. A Windows GitHub Actions workflow has been added to validate PowerShell syntax, generate/validate the sample XML configuration, confirm loopback defaults and check the proxy JavaScript syntax. The SQLite database file itself is expected to be created by the legacy SQLite connection when the server first starts; this must be verified.

The sample port assignments (chat TCP 8081, REST API 8080, login 8082 and proxy HTTP 3002) are local-test defaults, not confirmed production ports. The proxy chat port default matches its original source default. Confirm the complete network flow before changing firewall rules.

The repository's `pepperspray/App.config` is an application runtime configuration file with assembly binding redirects; it is not the main `peppersprayData/configuration.xml` required by the entry point.

## Compatibility findings requiring verification

### Protocol version

- `peppersprayPlugin/Locator.cs` declares `ProtocolVersion = "2"`.
- `pepperspray/SharedServices/Configuration.cs` defaults `MinimumProtocolVersion = 5`.
- `LoginService.CheckProtocolVersion` rejects numeric versions below the configured minimum.
- Verify which client/plugin version and runtime configuration are intended. Do not change the minimum or client version until the protocol contract is documented.

### TCP message framing

- `SharedServices/Models/Client.cs` parses received data as JSON.
- `pepperspraySocketIOProxy/app.js` writes JSON strings to a TCP socket.
- TCP is a byte stream and does not preserve write boundaries. A framing/partial-read test is required to establish whether the current implementation can split or coalesce messages incorrectly.
- Do not implement a new framing scheme until both endpoints and the expected legacy wire format are understood.

## Security findings

These are confirmed source-level concerns, not a penetration-test report:

- The legacy baseline logged password hashes and session tokens from `LoginService.cs`, and the proxy logged complete forwarded payloads.
- The recovery branch redacts password hashes/session tokens from the affected `LoginService.cs` messages and no longer logs full proxy payloads. This is a targeted mitigation, not a complete security review.
- Token generation uses `System.Random` and MD5-based construction.
- Password hashing uses an MD5-based construction.
- The password recovery flow generates a password and sends it by email.
- These mechanisms are not suitable for a new public service without a security redesign.
- For compatibility testing, use disposable test accounts and synthetic data. Never use real credentials.
- Do not expose the legacy server to the public Internet.

## Audit status

| Area | Status |
|---|---|
| Project/solution inventory | Initial pass complete |
| C# dependencies | Partial |
| External DLL provenance | Open |
| Node/npm dependency audit | Partial; lockfile present |
| Configuration schema | Initial sanitized template added; Windows validation pending |
| Runtime file inventory | Partial |
| Database schema | Initial table inventory complete |
| Wire protocol | Partial |
| Client compatibility | Not tested |
| Security review | Targeted log redaction committed; full review pending |
| Windows build | Not tested |

## Next audit actions

1. Run the preflight and runtime initializer on the Windows host.
2. Establish the provenance and exact versions of the external DLL references, especially `Spike.Runtime.dll`.
3. Restore npm dependencies from the existing lockfile on Windows.
4. Restore NuGet packages and build the main C# project.
5. Verify the SQLite directory/file is created at first startup.
6. Run a static review for any remaining credential/token logging and add regression checks.
