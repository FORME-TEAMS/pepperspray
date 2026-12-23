# Pepperspray — Windows Server Recovery

This repository contains the historical Pepperspray server codebase and the recovery work for the FORME-TEAMS project.

**Windows is the only supported platform for building, running, testing and hosting the Pepperspray server. macOS and Linux are not supported server platforms.**

**The original .NET Framework project remains unverified.** A side-by-side .NET 8 server project now builds on Windows CI, but live startup, MariaDB process integration and client compatibility are not yet verified. Do not treat this repository as a ready-to-deploy server.

## Recovery documentation

- [Roadmap](docs/ROADMAP.md)
- [Current project status](docs/PROJECT_STATUS.md)
- [Initial server audit](docs/SERVER_AUDIT.md)
- [Windows build preparation](docs/WINDOWS_BUILD_GUIDE.md)
- [Architecture and recovery decisions](docs/DECISIONS.md)
- [Test results log](docs/TEST_RESULTS.md)
- [Changelog](docs/CHANGELOG.md)
- [Windows recovery CI workflow](.github/workflows/windows-recovery-checks.yml)

## Current modernization work

`feature/chat-runtime-reliability` (draft [Pull Request #3](https://github.com/FORME-TEAMS/pepperspray/pull/3)), based on `recovery/direct-net8-mariadb`.

The historical `master` branch remains unchanged. The side-by-side .NET 8 x64 server project and MariaDB adapter build on Windows CI; live server startup and authorized client/protocol compatibility remain open validation gates.

## First setup on Windows

Run PowerShell from the repository root:

```powershell
git fetch origin
git checkout feature/chat-runtime-reliability
.\recovery\scripts\Invoke-Preflight.ps1
.\recovery\scripts\Initialize-PeppersprayData.ps1
```

Build the side-by-side .NET 8 server project, then start it in one PowerShell window:

```powershell
dotnet restore .\pepperspray\pepperspray.net8.csproj
dotnet build .\pepperspray\pepperspray.net8.csproj --no-restore --configuration Debug
.\recovery\scripts\Start-Pepperspray.ps1 -Configuration Debug
```

After `npm ci` has completed and the main server is running, start the Socket.IO proxy in a second PowerShell window:

```powershell
.\recovery\scripts\Start-PeppersprayProxy.ps1
```

The sample configuration binds listeners to `127.0.0.1` and disables public sign-up by default. It is for local validation only. See [WINDOWS_BUILD_GUIDE.md](docs/WINDOWS_BUILD_GUIDE.md) before attempting a build or startup.

## Safety and licensing

Keep the legacy server private during recovery. Use disposable test accounts and synthetic data. Do not commit credentials, private tokens, generated runtime configuration, production databases or proprietary client binaries. Runtime data is excluded by `.gitignore`. The repository does not declare a licence; verify rights for the source and all third-party/game-related components before redistribution or public operation.
