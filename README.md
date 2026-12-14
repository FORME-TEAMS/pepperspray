# Pepperspray — Legacy Server Recovery

This repository contains a historical Pepperspray server codebase and the recovery documentation for the FORME-TEAMS project.

**The legacy server has not yet been successfully built or run in the current recovery effort.** Do not treat this repository as a ready-to-deploy server.

## Recovery documentation

- [Roadmap](docs/ROADMAP.md)
- [Current project status](docs/PROJECT_STATUS.md)
- [Initial server audit](docs/SERVER_AUDIT.md)
- [Windows build preparation](docs/WINDOWS_BUILD_GUIDE.md)
- [Architecture and recovery decisions](docs/DECISIONS.md)
- [Test results log](docs/TEST_RESULTS.md)
- [Changelog](docs/CHANGELOG.md)

## Current recovery branch

`recovery/phase-0-foundation`

The branch adds documentation and a read-only Windows preflight script. The historical `master` branch remains unchanged.

## First step

On a private Windows development/test machine, clone the repository, checkout the recovery branch, then run:

```powershell
git clone https://github.com/FORME-TEAMS/pepperspray.git
cd pepperspray
git fetch origin
git checkout recovery/phase-0-foundation
.\recovery\scripts\Invoke-Preflight.ps1
```

See [WINDOWS_BUILD_GUIDE.md](docs/WINDOWS_BUILD_GUIDE.md) for the next steps.

## Safety and licensing

Keep the legacy server private during recovery. Use disposable test accounts and synthetic data. Do not commit credentials, private tokens, production databases or proprietary client binaries. The repository does not declare a licence; verify rights for the source and all third-party/game-related components before redistribution or public operation.
