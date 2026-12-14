# Pepperspray — Windows Server Recovery

This repository contains the historical Pepperspray server codebase and the recovery work for the FORME-TEAMS project.

**Windows is the only supported platform for building, running, testing and hosting the Pepperspray server. macOS and Linux are not supported server platforms.**

**The legacy server has not yet been successfully built or run in the current recovery effort.** Do not treat this repository as a ready-to-deploy server.

## Recovery documentation

- [Roadmap](docs/ROADMAP.md)
- [Current project status](docs/PROJECT_STATUS.md)
- [Initial server audit](docs/SERVER_AUDIT.md)
- [Windows build preparation](docs/WINDOWS_BUILD_GUIDE.md)
- [Architecture and recovery decisions](docs/DECISIONS.md)
- [Test results log](docs/TEST_RESULTS.md)
- [Changelog](docs/CHANGELOG.md)
- [Windows recovery CI workflow](.github/workflows/windows-recovery-checks.yml)

## Current recovery branch

`recovery/phase-0-foundation`

The branch adds recovery documentation, Windows PowerShell setup/launch scripts, a loopback-only sample configuration and targeted logging protections. The historical `master` branch remains unchanged.

## First setup on Windows

Run PowerShell from the repository root:

```powershell
git fetch origin
git checkout recovery/phase-0-foundation
.\recovery\scripts\Invoke-Preflight.ps1
.\recovery\scripts\Initialize-PeppersprayData.ps1
```

After the main server project has been built successfully, start the main server in one PowerShell window:

```powershell
.\recovery\scripts\Start-Pepperspray.ps1 -Configuration Debug
```

After `npm ci` has completed and the main server is running, start the Socket.IO proxy in a second PowerShell window:

```powershell
.\recovery\scripts\Start-PeppersprayProxy.ps1
```

The sample configuration binds listeners to `127.0.0.1` and disables public sign-up by default. It is for local validation only. See [WINDOWS_BUILD_GUIDE.md](docs/WINDOWS_BUILD_GUIDE.md) before attempting a build or startup.

## Safety and licensing

Keep the legacy server private during recovery. Use disposable test accounts and synthetic data. Do not commit credentials, private tokens, generated runtime configuration, production databases or proprietary client binaries. Runtime data is excluded by `.gitignore`. The repository does not declare a licence; verify rights for the source and all third-party/game-related components before redistribution or public operation.
