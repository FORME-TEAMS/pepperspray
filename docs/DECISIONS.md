# Architecture and Recovery Decisions

This file records decisions so they are not silently changed between work sessions.

## D-001 — Preserve the original source baseline

**Status:** Accepted  
**Decision:** Keep the existing `master` branch as the historical source baseline. Recovery work happens in dedicated branches.  
**Reason:** We need a known-good reference for comparisons and rollback.

## D-002 — Windows is the only supported server platform

**Status:** Accepted  
**Decision:** All server development, dependency restoration, compilation, testing, hosting and production operation take place on Windows. Windows 10/11 is the initial development/test environment; a Windows Server release will be selected for permanent hosting after the first successful startup. macOS, Linux and WSL are not supported server environments.  
**Reason:** The legacy solution contains .NET Framework projects and Windows-specific Visual Studio project tooling, and the project owner has confirmed a Windows host is available.

## D-003 — Restore before modernizing

**Status:** Accepted  
**Decision:** First reproduce the legacy build and runtime on Windows. Modernization follows in small, testable slices.  
**Reason:** A working baseline is needed to distinguish inherited defects from migration defects.

## D-004 — Original client is a compatibility target, not a dependency for the future product

**Status:** Accepted with legal/technical gate  
**Decision:** Attempt compatibility testing only with client files the project owner is authorized to use. Do not bypass official access controls or redistribute proprietary client assets.  
**Reason:** This can validate the restored server without making the future Remastered client dependent on the original game.

## D-005 — No public exposure during recovery

**Status:** Accepted  
**Decision:** Keep all legacy services on loopback/private network until security review and deployment hardening are complete.  
**Reason:** Legacy source contains insecure credential/token handling and logging patterns.

## D-006 — Do not select migration technology versions prematurely

**Status:** Accepted  
**Decision:** Pin Node/.NET/runtime versions only after the legacy dependency and compatibility tests are documented.  
**Reason:** Premature upgrades can hide or introduce incompatibilities.

## D-007 — Separate server restoration from standalone client development

**Status:** Accepted  
**Decision:** Server recovery is the first milestone. A new Unity client is a later, separately scoped project.  
**Reason:** It reduces the initial scope and produces a testable backend earlier.

## D-008 — Keep runtime data out of source control

**Status:** Accepted  
**Decision:** Generated configuration, token salt, SQLite database, user content and proxy logs stay in the local Windows runtime-data directory and are ignored by Git. A sanitized example configuration may be committed.  
**Reason:** Prevent accidental disclosure or overwrite of secrets and user data.
