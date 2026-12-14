# Architecture Decision Records — Pepperspray Remastered

## ADR-001 — Windows-only server platform

- **Status:** Accepted
- **Decision:** Windows is the only supported server development, restore, build, test, hosting and deployment platform.
- **Reason:** Explicit owner requirement and current development environment.
- **Consequences:** PowerShell and Windows-native runbooks are maintained; no Linux/macOS/WSL deployment targets are planned.

## ADR-002 — Direct modernization of the existing server

- **Status:** Accepted
- **Date:** 2026-12-14
- **Decision:** Modernize the existing Pepperspray main server project in place rather than building a parallel clean-room server.
- **Reason:** Preserve existing service logic, data semantics and client/server protocol behaviour while reducing duplicated implementation.
- **Consequences:**
  - Keep the existing source tree, namespaces and domain/service boundaries as the starting point.
  - Convert the main server project and update dependencies in small reviewable changes.
  - Preserve wire protocol messages and version negotiation during the first conversion.
  - The plugin and Node.js proxy remain separate components; neither is automatically retargeted with the main server.
  - The original `master` branch and baseline commit remain untouched.

## ADR-003 — .NET 8 target

- **Status:** Accepted by owner with lifecycle risk
- **Date:** 2026-12-14
- **Decision:** Target .NET 8 for the direct modernization as explicitly selected by the owner.
- **Reason:** It is the owner's chosen installed SDK/runtime and the immediate target for the migration.
- **Risk:** Microsoft ended .NET 8 support on 2026-11-10. No further security updates or technical support are provided for this release.
- **Consequence:** Use the latest available .NET 8 patch for development compatibility, but do not describe it as currently supported. Before public/production launch, require an explicit runtime lifecycle review and decision about moving to a supported LTS version.
- **Reference:** https://dotnet.microsoft.com/en-us/platform/support/policy

## ADR-004 — MariaDB as primary persistence

- **Status:** Accepted
- **Date:** 2026-12-14
- **Decision:** MariaDB will replace SQLite as the primary runtime database.
- **Reason:** Owner already operates MariaDB and selected it as the new persistent store.
- **Consequences:**
  - Inventory existing SQLite tables, columns, indexes, constraints and CRUD operations before creating schema.
  - Keep the existing database service boundary initially to reduce changes to feature services.
  - Implement MariaDB schema migrations and integration tests.
  - Preserve an export/import path from SQLite until data parity and migration are proven.
  - Do not commit credentials or production database dumps.
- **Implementation note:** MySqlConnector with Dapper is a proposed provider/data-access combination, not yet an approved dependency; verify versions and API fit before adding packages.

## ADR-005 — Keep Node.js Socket.IO proxy initially

- **Status:** Accepted
- **Decision:** Retain the current separate Node.js Socket.IO proxy during the first .NET 8 server conversion.
- **Reason:** Avoid combining protocol compatibility, runtime migration and proxy replacement into one risky change.
- **Consequences:** Test proxy-to-server framing and endpoint compatibility separately. Upgrade or replace the proxy only after backend integration is stable.

## ADR-006 — Keep the game plugin isolated

- **Status:** Accepted
- **Decision:** Do not retarget the legacy .NET Framework 4.0 game plugin as part of the main server .NET 8 conversion.
- **Reason:** It contains game/client-specific dependencies and machine-specific paths; its role and legal provenance need independent review.
- **Consequences:** The server conversion must not silently pull plugin/game binaries into the new server output or repository artifacts.
