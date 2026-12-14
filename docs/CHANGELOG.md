# Changelog

All notable changes to the recovery documentation and Remastered work are recorded here.

## 2026-12-14

### Added
- Repository landing page and initial recovery roadmap.
- Static audit of the legacy solution, dependencies, configuration paths, compatibility risks and security findings.
- Windows-only build guide and PowerShell recovery scripts.
- Loopback-only sample runtime configuration and idempotent data initializer.
- Windows launchers for the main server and Socket.IO proxy.
- Windows GitHub Actions validation for PowerShell syntax, configuration generation, Node syntax, targeted log regression, idempotence and Git-ignore rules.
- Test-results log and project status tracking.
- Direct .NET 8 + MariaDB migration plan.
- Explicit architecture decision record for direct modernization of the existing server code.

### Changed
- Windows is the only supported server build/runtime/deployment platform.
- Owner-approved modernization target is .NET 8, MariaDB and direct in-place modernization of the existing main server project.
- The existing Node.js Socket.IO proxy is retained initially.
- The legacy .NET Framework 4.0 game plugin remains isolated until its dependencies and compatibility role are understood.
- The roadmap now prioritizes SDK-style .NET 8 conversion and MariaDB persistence instead of a later clean-room backend rewrite.

### Validation and progress
- Windows recovery CI checks passed on `windows-latest`.
- Owner ran Windows 11 preflight and initialized local runtime data.
- Owner reported Visual Studio 2022 Build Tools, NuGet 8.0.1 and 38 restored NuGet packages; legacy build remains blocked by its .NET Framework 4.6.1 targeting requirements and external references.
- New branch `recovery/direct-net8-mariadb` created from `recovery/phase-0-foundation`.
- No .NET 8 project conversion, MariaDB integration, server startup or client compatibility test has yet passed.

### Notes
- Legacy `master` remains unchanged.
- .NET 8 reached end of support on 2026-11-10; this is recorded as an accepted development constraint and a production security risk requiring review before public launch.
- No proprietary client DLLs, game assets or credentials were added.
