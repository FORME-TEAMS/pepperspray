# Architecture and Recovery Decisions

This file records decisions so they are not silently changed between work sessions.

## D-001 — Preserve the original source baseline

**Status:** Accepted  
**Decision:** Keep the existing `master` branch as the historical source baseline. Recovery work happens in dedicated branches.  
**Reason:** We need a known-good reference for comparisons and rollback.

## D-002 — Windows is the initial server/build target

**Status:** Accepted  
**Decision:** The original server will first be built and tested on Windows. The eventual private deployment will also run on Windows.  
**Reason:** The legacy solution contains .NET Framework projects and Windows-specific Visual Studio project tooling.

## D-003 — Restore before modernizing

**Status:** Accepted  
**Decision:** First reproduce the legacy build and runtime. Modernization follows in small, testable slices.  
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
