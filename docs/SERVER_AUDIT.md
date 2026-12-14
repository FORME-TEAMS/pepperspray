# Legacy Pepperspray — Initial Server Audit

**Baseline:** `e6afef4a49666d6c45630d3844a96dbb2328d414`  
**Audit type:** Static source inspection only  
**Build/runtime status:** Not tested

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
- The project uses a Visual Studio Node.js project file; the old Visual Studio Node.js tooling may be needed for solution-level IDE integration. The proxy can also be evaluated independently with Node/npm.

## Startup topology and runtime inputs

The main entry point `pepperspray/pepperspray.cs`:
- loads `peppersprayData/configuration.xml` relative to the process working directory;
- initializes the Chat Server, REST API and Login Server listeners;
- in Debug builds, overrides the configured listener addresses to `127.0.0.1`.

The database layer opens:
- `peppersprayData/database/database.sqlite`

It creates tables for characters, users, photo slots, friend relationships, gifts, offline messages and blacklist records. The tracked baseline tree does not contain `peppersprayData/configuration.xml` or the database directory/file. The first-run procedure must therefore provide the configuration and ensure the database parent directory exists before startup.

The Socket.IO proxy source currently:
- connects to `localhost:8081`;
- listens for Socket.IO clients on port `3002`.

These are source defaults, not confirmed production ports. The final port map must be verified against the complete configuration and network flow.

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

- `LoginService.cs` writes password hashes and session tokens into application logs in several paths.
- Token generation uses `System.Random` and MD5-based token construction.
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
| Configuration schema | Partial |
| Runtime file inventory | Partial |
| Database schema | Initial table inventory complete |
| Wire protocol | Partial |
| Client compatibility | Not tested |
| Security review | Initial source findings |
| Windows build | Not tested |

## Next audit actions

1. Confirm the full runtime file tree and all paths read/written by code.
2. Establish the provenance and exact versions of the external DLL references.
3. Build a sanitized sample XML configuration from the parser's required nodes, with placeholders for secrets.
4. Verify first-run database directory creation/initialization.
5. Restore npm dependencies from the existing lockfile on Windows and record the Node/npm versions.
6. Build the main C# project and capture all compiler/reference errors.
