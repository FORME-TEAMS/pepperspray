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
- The project file contains a reference to `Spike.Runtime.dll` through a machine-specific path ending in `usr\local\Spike.Runtime.dll`.
- The project file contains Unity/3DXChat networking references. Some references point to `pepperspray/dlls`; other references point to a machine-specific path.
- Package restore and compilation have not yet been tested on Windows.

### Client plugin

- Target framework: .NET Framework 4.0.
- The project file contains absolute references under `E:\Stuff\3DXChat390Original\...` and `E:\Stuff\3DXChat390_EZ\...`.
- These references include `Assembly-CSharp.dll`, `ThreeDXChat.Networking.dll`, `UnityEngine.dll` and `UnityScript.Lang.dll`.
- This indicates a dependency on a particular local client installation/build. It does not provide the original Unity game source.
- Do not replace these files with arbitrary DLLs or redistribute them without rights.

### Socket.IO proxy

- The manifest declares Express `^4.17.1`, Socket.IO `^2.2.0` and Winston `^3.2.1`.
- No Node.js engine constraint is declared in the inspected manifest.
- Runtime version and dependency resolution must be pinned after a controlled installation/test.
- The project uses a Visual Studio Node.js project file; the old Visual Studio Node.js tooling may be needed for solution-level IDE integration. The proxy can also be evaluated independently with Node/npm.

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

## Configuration and runtime data

The configuration loader expects an XML configuration tree with login server, chat server, REST API, token salt, and other settings. A complete sample configuration and data-directory inventory has not yet been established.

Next audit actions:
1. Trace the exact configuration filename and working-directory resolution in the entry point.
2. Find every file/directory read or written at runtime.
3. Document database schema creation and migration behaviour.
4. Identify required preset/world/photo resources and whether they are included.
5. Build a sanitized sample configuration with placeholder secrets only after the schema is fully traced.

## Audit status

| Area | Status |
|---|---|
| Project/solution inventory | Initial pass complete |
| C# dependencies | Partial |
| External DLL provenance | Open |
| Node/npm dependency audit | Partial |
| Configuration schema | Partial |
| Runtime file inventory | Open |
| Database schema | Open |
| Wire protocol | Partial |
| Client compatibility | Not tested |
| Security review | Initial source findings |
| Windows build | Not tested |
