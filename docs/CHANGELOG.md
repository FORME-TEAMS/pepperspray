# Changelog

All notable changes to the recovery documentation and Remastered work are recorded here.

## 2026-12-14

### Added
- Repository landing page and recovery roadmap v1.1.
- Initial project status and verified repository baseline.
- Static audit of the legacy solution, dependencies, configuration paths, compatibility risks and security findings.
- Windows-only build and first-startup guide.
- Read-only PowerShell preflight script, including Windows-only platform and recovery-file checks.
- Loopback-only sample runtime configuration.
- PowerShell runtime-data initializer that generates a per-install token salt and preserves existing configuration.
- PowerShell foreground launchers for the main server and Socket.IO proxy.
- Windows GitHub Actions workflow for PowerShell syntax, local config generation and Node syntax checks.
- Architecture/recovery decisions and test-results log template.

### Changed
- Windows is now explicitly the only supported server build/runtime/deployment platform.
- Socket.IO proxy listener addresses and ports can be configured through Windows environment variables and default to loopback.
- Authentication and proxy log messages redact password hashes, session tokens and forwarded payload contents.
- Git ignores generated runtime configuration, SQLite data and proxy log files.

### Validation and progress
- Windows recovery CI validations passed on `windows-latest` (PowerShell syntax, sample config generation/validation, Node syntax, targeted secret-log regression, initializer idempotence and runtime-data Git-ignore checks).
- Owner ran Windows 11 preflight successfully and initialized local runtime data; NuGet restore and compilation are blocked pending MSBuild/NuGet toolchain setup.
- The main .NET Framework server build and full runtime/client validation have not yet been performed.

### Notes
- All recovery work is on `recovery/phase-0-foundation`.
- Draft review: [PR #1](https://github.com/FORME-TEAMS/pepperspray/pull/1).
- Legacy `master` source has not been modified.
- GitHub Issues are disabled; the status document is the current task tracker.
