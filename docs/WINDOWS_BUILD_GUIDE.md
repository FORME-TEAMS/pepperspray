# Windows Build and First Startup — Pepperspray

Windows is the **only supported platform** for server development, dependency restoration, compilation, testing and hosting. macOS, Linux and WSL are not supported server environments.

This guide prepares a private Windows development/test machine. It does not claim the project currently builds or starts.

## 1. Recommended Windows environment

Use a dedicated Windows 10/11 x64 machine or VM for the first build. After a successful local startup and compatibility checks, select a supported Windows Server release for permanent hosting.

Install:
- Git for Windows.
- Visual Studio 2022 Community or Build Tools with **Desktop development with .NET**.
- The .NET Framework 4.6.1 Developer/Targeting Pack required by the main project.
- .NET Framework 4.0 targeting support for the legacy plugin if it must be built.
- NuGet tooling / Visual Studio NuGet Package Restore.
- Node.js and npm for the Socket.IO proxy. Select a compatible version after testing the old dependency tree; the repository does not declare a Node engine range.
- Optional: Visual Studio Node.js tooling only if opening/building the legacy `.njsproj` inside Visual Studio is required.

Do not use WSL or a Linux/macOS host for server build/runtime work. Do not install arbitrary DLL bundles from third-party download sites.

## 2. Checkout the recovery branch

Open Windows PowerShell:

```powershell
New-Item -ItemType Directory -Force C:\src | Out-Null
Set-Location C:\src
git clone https://github.com/FORME-TEAMS/pepperspray.git
Set-Location .\pepperspray
git fetch origin
git checkout recovery/phase-0-foundation
git status
git rev-parse HEAD
```

Record the output of `git rev-parse HEAD` in the build report.

## 3. Run the read-only preflight

From the repository root:

```powershell
.\recovery\scripts\Invoke-Preflight.ps1
```

The script inventories expected project files, checks declared C# `HintPath` references, and reports the available Git/MSBuild/Node/npm/NuGet commands. It does not install software, change files, restore packages, compile code, or start services.

Save the output locally for the sprint report. Review missing DLL references; do not download replacements from untrusted sites.

## 4. Initialize local runtime data

From the repository root:

```powershell
.\recovery\scripts\Initialize-PeppersprayData.ps1
```

This creates:
- `peppersprayData\configuration.xml` from the sanitized example, only if no config already exists;
- a unique 256-bit random token salt in the generated config;
- `peppersprayData\database\` for the SQLite file.

The script preserves an existing config and never creates or overwrites the database file. The generated sample binds the main server listeners to `127.0.0.1`, disables public sign-up and disables reCAPTCHA/static redirection until they are configured. SMTP values are placeholders; email features will not work until valid SMTP settings are supplied. Runtime data is ignored by Git.

## 5. Restore NuGet packages

Open `pepperspray.sln` in Visual Studio and allow NuGet restore, or use the NuGet CLI available on the machine:

```powershell
nuget restore .\pepperspray.sln
```

Do not commit the generated `packages\` directory. The repository ignores it.

## 6. First build target: main server only

Build the main server project first, separately from the legacy plugin and Node.js project:

```powershell
msbuild .\pepperspray\pepperspray.csproj /t:Build /p:Configuration=Debug /verbosity:minimal
```

This is a diagnostic first attempt. It may fail until the missing external reference(s), framework targeting pack and package restore issues are resolved.

Record:
- Windows edition/build;
- Visual Studio/MSBuild version;
- .NET Framework targeting packs installed;
- NuGet version and restore output;
- full first build output;
- every missing reference, without downloading an unverified replacement.

The main project currently references `Spike.Runtime.dll` through an old machine-specific path. This file is not tracked in the repository. Do not substitute an unrelated DLL.

## 7. Restore the Socket.IO proxy

The repository includes both `package.json` and a tracked npm lockfile (lockfile version 1). After recording Node/npm versions:

```powershell
Set-Location C:\src\pepperspray\pepperspraySocketIOProxy
node --version
npm --version
npm ci
```

If the installed npm version cannot consume the old lockfile, stop and record the error before regenerating or upgrading the lockfile.

After the main server is running, open a second Windows PowerShell window from the repository root and start the proxy:

```powershell
.\recovery\scripts\Start-PeppersprayProxy.ps1
```

The launcher checks Node.js and the required installed modules, keeps the repository's existing process environment overrides, and defaults to loopback-only binding.

Proxy defaults are loopback-only. For a controlled LAN test, set these environment variables deliberately in the Windows process environment:
- `PEPPERSPRAY_SERVER_ADDRESS` — address of the legacy chat TCP listener (default `127.0.0.1`);
- `PEPPERSPRAY_CHAT_PORT` — chat TCP port (default `8081`);
- `PEPPERSPRAY_PROXY_BIND_ADDRESS` — Socket.IO HTTP bind address (default `127.0.0.1`);
- `PEPPERSPRAY_PROXY_PORT` — Socket.IO HTTP port (default `3002`).

Do not expose the proxy publicly during recovery.

## .NET 8 server project — first restore/build

The repository now pins SDK `8.0.428` through root `global.json`. The Windows CI restore/build has passed for both the main server project (42 warnings, 0 errors) and the adapter harness (0 warnings, 0 errors). From the repository root, confirm the selected SDK and restore/build the side-by-side SDK-style server project:

```powershell
dotnet --version
dotnet restore .\pepperspray\pepperspray.net8.csproj
dotnet build .\pepperspray\pepperspray.net8.csproj --no-restore --configuration Debug
```

The expected SDK version is `8.0.428`. The new project targets `net8.0-windows` x64 and deliberately leaves the original `pepperspray.csproj` unchanged. It excludes the old SQLite-backed `SharedServices/Database.cs`; `CIO/SQLite.cs` and SQLite model attributes are retained for source compatibility while the runtime persistence service is MariaDB. The new project references tracked `ThreeDXChat.Networking.dll` and `UnityEngine.dll` only when those files exist. The old project also names `Spike.Runtime.dll`, but that binary is not in the repository; do not download an arbitrary replacement. If the .NET 8 build reports a missing type from it, we will identify the exact source dependency before deciding how to proceed.

A Windows GitHub Actions workflow also runs restore/build for this project: [Pepperspray .NET 8 server build](../.github/workflows/net8-server-build.yml).

Do not start the new server until restore and build both succeed and the runtime configuration is confirmed to bind to loopback.
## 8. MariaDB environment for the .NET 8 branch

The new MariaDB `Database` service reads its connection settings from the process environment; it does not put database credentials in `configuration.xml`. Set these variables in the same PowerShell session that will run the server or test harness:

```powershell
$env:PEPPERSPRAY_DB_HOST = "127.0.0.1"
$env:PEPPERSPRAY_DB_PORT = "3306"
$env:PEPPERSPRAY_DB_NAME = "pepperspray_dev"
$env:PEPPERSPRAY_DB_USER = "LifeGold"
$env:PEPPERSPRAY_DB_PASSWORD = Read-Host "MariaDB password"
```

For a persistent Windows host, use a protected secret store or service-level environment configuration rather than a plaintext script. Do not commit credentials. The current old-style main project still uses the SQLite `Database.cs`; MariaDB becomes the active runtime service only after the SDK-style .NET 8 project conversion excludes that legacy file and includes the MariaDB service/adapter. Do not launch the current main project expecting MariaDB until that conversion and build are complete.

## 9. Launch the main server

After a successful .NET 8 build and after initializing runtime data, run from the repository root:

```powershell
.\recovery\scripts\Start-Pepperspray.ps1 -Configuration Debug
```

The launcher keeps the repository root as the process working directory because the legacy code resolves its configuration and SQLite paths relative to that directory. It runs in the foreground; press Ctrl+C to stop it. A Windows Service / automatic-start deployment will be designed only after the console startup and shutdown behaviour have been verified.

## 10. Plugin build

The plugin references game-specific DLLs through absolute paths on the original author's machine. Do not attempt to build it until:
- the exact required client version is known;
- the user has lawful access to the relevant client files;
- the DLL versions and architecture are recorded;
- the right to use those binaries for the intended purpose has been established.

Do not put proprietary client DLLs in this repository unless redistribution rights are confirmed.

## 11. Safe test rules

- Use disposable local test accounts only.
- Use a fresh test database, not production data.
- Keep services bound to loopback during the first tests.
- Restrict Windows Firewall inbound rules to the test machine/network.
- Do not configure public DNS or public port forwarding yet.
- Do not paste passwords, API keys, mail credentials, session tokens or full unredacted logs into issues or chat.
- Stop the service if it logs credential material; redact logs before sharing.

## 12. What to send back after the first build attempt

Provide:
1. Windows version (Settings → System → About).
2. Visual Studio edition/version.
3. Output of `dotnet --info`, `msbuild -version`, `node --version` and `npm --version`.
4. The complete first build error output, with local usernames and sensitive paths redacted if desired.
5. Whether NuGet restore completed.
6. Output from `Invoke-Preflight.ps1`.
7. Whether the runtime initializer completed and whether the config was created or preserved.

Do not fix errors by swapping DLLs or changing protocol versions before we identify the cause.
