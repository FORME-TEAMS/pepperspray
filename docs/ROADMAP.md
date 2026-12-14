# Pepperspray Remastered — Roadmap

**Roadmap version:** 1.1  
**Status:** Approved plan; implementation not yet runtime-verified  
**Legacy baseline:** `master` at `e6afef4a49666d6c45630d3844a96dbb2328d414`  
**Supported server platform:** Windows only  
**Project owner/operator:** FORME-TEAMS

## Platform policy

Windows is the only supported operating system for server development, dependency restoration, compilation, testing, hosting and production operation. Windows 10/11 is the initial development/test environment; a Windows Server release will be selected for permanent hosting after the first successful startup and compatibility checks. macOS, Linux and WSL are not supported server environments and will not be maintained as deployment targets.

All server setup scripts, launch instructions, operational runbooks and future deployment automation must target Windows PowerShell and Windows-native tooling.

## Mission

Restore the historical Pepperspray server as faithfully as is practical, validate its behaviour in a controlled Windows environment, and then modernize it without losing its useful social/gameplay features.

The first milestone is a working, testable server. The original 3DXChat client is only a compatibility test target where the owner has lawful access and the required rights. A standalone client is a later project and is not a prerequisite for server recovery.

## Working principles

1. Preserve the legacy source and its baseline commit. Do not rewrite history or make experimental changes on `master`.
2. Work in short, reviewable branches and commits.
3. Distinguish source inspection from a successful build, and a successful build from a successful runtime test.
4. Never commit credentials, private tokens, mail passwords, production database files, or private client/game binaries.
5. Keep the initial server private and isolated. Do not expose an unverified legacy service to the public Internet.
6. Verify rights and licences for the server source, client, plugins, and third-party binaries before redistribution or public operation.
7. Record every test with environment, steps, expected result, actual result, and logs with secrets redacted.
8. Keep the server platform Windows-only; do not add or maintain macOS/Linux deployment paths.

## Phases and exit criteria

| Phase | Scope | Estimate | Exit criteria |
|---|---|---:|---|
| 0. Project foundation | Branching, roadmap, status, audit and Windows build notes | 1–3 days | Documentation committed; legacy baseline preserved |
| 1. Source audit | Inventory projects, source files, DLLs, NuGet/npm dependencies, configuration, protocols, storage and licences | 1–2 weeks | Dependency and missing-file inventory; component map; risk register |
| 2. Reproducible Windows build | Prepare Windows build machine; restore dependencies; resolve paths and missing references without replacing proprietary files | 2–4 weeks | Main server builds reproducibly; proxy install is documented; unresolved blockers listed |
| 3. Windows runtime configuration | Reconstruct sample configuration, data directories, database initialization and storage paths | 1–2 weeks | Clean Windows environment can be initialized from documented PowerShell steps |
| 4. First server startup | Start and observe Login Server, REST API, Chat Server and Socket.IO Proxy on Windows | 1–3 weeks | Each component starts; local health/connectivity checks pass; logs are usable |
| 5. Client compatibility | Verify protocol/version negotiation, login, reconnect, character load, room entry and chat using an authorized compatible client | 2–6 weeks | Repeatable end-to-end test passes, or exact incompatibilities are documented |
| 6. Feature recovery | Validate characters, rooms, chat, friends, groups, gifts, photos, worlds, messages, moderation and economy | 4–8 weeks | Feature matrix marks each feature as pass, partial, blocked or not implemented |
| 7. Security and reliability | Remove credential/token logging; replace weak token/password handling; input validation; connection framing; backups; error handling | 3–5 weeks | Security review and regression tests pass for agreed scope |
| 8. Private Windows deployment | Windows Server host, firewall, TLS/reverse proxy where compatible, monitoring, backups and recovery runbook | 1–3 weeks | Private beta environment can be deployed and restored |
| 9. Remaster backend | Migrate in controlled slices to a supported .NET platform and modern storage/API architecture on Windows | Separate estimate after Phase 8 | Feature parity and migration tests pass |
| 10. Standalone client | Unity client, launcher, avatar/world systems, multiplayer and social features | Separate estimate after requirements and asset rights review | Independent client connects to the Remastered backend |

Estimates are planning ranges, not guarantees. Several phases may overlap only after their dependencies are understood. The first eight phases are expected to take roughly 3–6 months for a solo owner working intensively, subject to build blockers and client compatibility.

## First playable milestone

The first meaningful end-to-end milestone is:

- server components run in a private Windows test environment;
- a test account can authenticate;
- a character can be loaded;
- two authorized test clients can enter the same room;
- both clients can see each other's presence/movement if supported by the legacy protocol;
- chat messages are delivered;
- data survives a server restart;
- logs contain no passwords, password hashes, session tokens or other secrets.

If the original client cannot lawfully or technically be used, the same milestone will be pursued with a minimal test harness or a new client protocol adapter, without bypassing official access controls.

## Definition of done for each task

A task is complete only when:
- the code/documentation change is committed;
- the exact test command or manual steps are recorded;
- the expected and actual results are recorded;
- unresolved issues are linked;
- no secrets or unlicensed binaries have been added.

## Current next action

Complete Phase 1: finish the source/dependency inventory, run the Windows preflight and initialize a clean local runtime-data directory. Then restore NuGet/npm dependencies and perform the first Windows build. Do not start broad refactoring until the baseline build and runtime behaviour are understood.
