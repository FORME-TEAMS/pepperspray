# Windows Build Preparation — Legacy Pepperspray

This guide prepares a **private Windows development/test machine**. It is not a production deployment guide and does not claim the project currently builds.

## 1. Recommended environment

Use a dedicated Windows 10/11 x64 machine or VM for the first build. Production deployment will also target Windows, but choose the exact Windows Server release only after the local runtime test succeeds.

Install:
- Git for Windows.
- Visual Studio 2022 Community or Build Tools with **Desktop development with .NET**.
- The .NET Framework 4.6.1 Developer/Targeting Pack required by the main project.
- .NET Framework 4.0 targeting support for the legacy plugin if it must be built.
- NuGet tooling / Visual Studio NuGet Package Restore.
- Node.js and npm for the Socket.IO proxy. Select a compatible version after testing the old dependency tree; the repository does not declare a Node engine range.
- Optional: Visual Studio Node.js tooling only if opening/building the legacy `.njsproj` inside Visual Studio is required.

Do not install arbitrary DLL bundles from third-party download sites.

## 2. Checkout the recovery branch

Open PowerShell:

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

## 4. Restore NuGet packages

Open `pepperspray.sln` in Visual Studio and allow NuGet restore, or use the NuGet CLI available on the machine:

```powershell
nuget restore .\pepperspray.sln
```

Do not commit the generated `packages\` directory. The repository ignores it.

## 5. First build target: main server only

Build the main server project first, separately from the legacy plugin and Node.js project:

```powershell
msbuild .\pepperspray\pepperspray.csproj /t:Build /p:Configuration=Debug /verbosity:minimal
```

This is a diagnostic first attempt. It may fail until the missing external reference(s), framework targeting pack, and package restore issues are resolved.

Record:
- Windows edition/build;
- Visual Studio/MSBuild version;
- .NET Framework targeting packs installed;
- NuGet version and restore output;
- full first build output;
- every missing reference, without downloading an unverified replacement.

## 6. Inspect the proxy independently

The repository includes both `package.json` and a tracked npm lockfile (lockfile version 1). After recording Node/npm versions, try a clean lockfile-based install:

```powershell
Set-Location C:\src\pepperspray\pepperspraySocketIOProxy
node --version
npm --version
npm ci
```

If the installed npm version cannot consume the old lockfile, stop and record the error before regenerating or upgrading the lockfile. Do not expose the proxy publicly during this phase.

## 7. Runtime data prerequisites

The main entry point expects `peppersprayData\configuration.xml`. The database layer opens `peppersprayData\database\database.sqlite`.

The tracked baseline does not include these runtime data paths. Do not invent production settings or secrets. We will reconstruct a sanitized sample configuration from the parser and create the required directories as part of the controlled first-run setup.

## 8. Plugin build

The plugin references game-specific DLLs through absolute paths on the original author's machine. Do not attempt to build it until:
- the exact required client version is known;
- the user has lawful access to the relevant client files;
- the DLL versions and architecture are recorded;
- the right to use those binaries for the intended purpose has been established.

Do not put proprietary client DLLs in this repository unless redistribution rights are confirmed.

## 9. Safe test rules

- Use disposable local test accounts only.
- Use a fresh test database, not production data.
- Bind services to loopback or a private LAN during initial tests.
- Restrict Windows Firewall inbound rules to the test machine/network.
- Do not configure public DNS or public port forwarding yet.
- Do not paste passwords, API keys, mail credentials, session tokens or full unredacted logs into issues or chat.
- Stop the service if it logs credential material; redact logs before sharing.

## 10. What to send back after the first build attempt

Provide:
1. Windows version (Settings → System → About).
2. Visual Studio edition/version.
3. Output of `dotnet --info`, `msbuild -version`, `node --version` and `npm --version`.
4. The complete first build error output, with local usernames and sensitive paths redacted if desired.
5. Whether NuGet restore completed.
6. Output from `Invoke-Preflight.ps1`.

Do not fix errors by swapping DLLs or changing protocol versions before we identify the cause.
