# Pepperspray Management API

**Base URL:** http://127.0.0.1:8050  
**Host policy:** IPv4 loopback only. The management listener is not intended to be exposed on a LAN or the public Internet.  
**Authentication:** Every /api/* route except GET /api/status requires X-Management-Token. GET /health is an unauthenticated liveness probe.  
**Cache policy:** Management responses set Cache-Control: no-store.

## Database migration prerequisite

Before enabling the currency-adjustment or login-status-reset endpoints, apply migrations `001_initial_schema.sql` and `002_management_idempotency.sql` in order to the exact MariaDB schema configured by `PEPPERSPRAY_DB_NAME`. The SQL files do not select a schema themselves; choose it in the MariaDB client command. See [MARIADB_SCHEMA.md](MARIADB_SCHEMA.md) for PowerShell instructions. If an earlier draft of migration 002 was already applied, do not rerun it blindly; inspect the deployed table and prepare a forward migration if its columns differ.

## Authentication

Set a random management token of at least 32 characters in the environment of the server process as PEPPERSPRAY_MANAGEMENT_TOKEN. Restart the server after changing it. Never commit the token or paste it into issue trackers or chat.

Example PowerShell for a local operator shell (use the same shell to launch the server and make requests):

    $env:PEPPERSPRAY_MANAGEMENT_TOKEN = [Convert]::ToBase64String(
        [Security.Cryptography.RandomNumberGenerator]::GetBytes(48)
    )
    $Headers = @{ "X-Management-Token" = $env:PEPPERSPRAY_MANAGEMENT_TOKEN }
    $Base = "http://127.0.0.1:8050"

    Invoke-RestMethod "$Base/health"
    Invoke-RestMethod "$Base/api/status"
    Invoke-RestMethod "$Base/api/services" -Headers $Headers

If the token is absent or shorter than 32 characters, protected API routes return HTTP 503. A missing or incorrect token returns HTTP 401. Requests not originating from loopback are rejected with HTTP 403.

## Read endpoints

| Method and path | Purpose |
|---|---|
| GET /health | Liveness of the management HTTP host; no token |
| GET /api/status | Process ID, runtime, uptime, memory and CPU counters; no token |
| GET /api/world | Online player, room, lobby and group counts |
| GET /api/players | Online character summaries |
| GET /api/players/{characterId} | One online character, safe account summary, lobby and group |
| GET /api/sessions | Online session age and idle time; no session token or remote endpoint |
| GET /api/accounts?limit=50 | Account summaries; limit is clamped to 1–100 |
| GET /api/accounts/{accountId} | One account and safe character summaries |
| POST /api/accounts/{accountId}/status/reset | Clear a non-admin account's custom login response status; restores the default `ok` response |
| GET /api/rooms | Active room summaries |
| GET /api/rooms/{identifier} | One room's safe operational settings |
| PUT /api/rooms/{identifier}/settings | Update moderation and visibility settings on a non-permanent room; requires a reason |
| POST /api/rooms/{identifier}/close | Close a non-permanent room through the existing room lifecycle; requires a reason |
| GET /api/groups | Active groups and online member summaries |
| GET /api/groups/{groupId:int} | One active group and its online members |
| POST /api/groups/{groupId}/members/{characterId}/remove | Remove an online member from a group and move them into a new private group; requires a reason |
| GET /api/database/schema | Read-only schema readiness: selected schema/version, missing tables/columns, incompatible ledger column definitions, primary key/index shape, and non-InnoDB required tables |
| GET /api/database | MariaDB connectivity probe; no connection string or credentials |
| GET /api/services | TCP readiness probes for Chat, Login and REST listeners (one-second timeout per probe) |
| GET /api/config | Allow-listed non-secret runtime configuration |
| GET /api/audit?limit=100 | Recent audit records across the active file and up to five rotated backups; limit is clamped to 1–200 |

Account and character projections intentionally omit password hashes, session tokens, appearance and profile JSON. Room details omit radio URLs, prompts and moderator names.

## Audited administrative operations

All mutations require the management token and a successful audit append before the action is attempted. If the initial audit append fails, the operation must not proceed.

### Reset account login response status

POST /api/accounts/{accountId}/status/reset

JSON body:

    {
      "reason": "Restore normal login response after support review"
    }

This clears the legacy `User.Status` field for a non-admin account. The login response builder then falls back to `answer=ok`. This is **not** an account ban/unban or a general account activation control: the legacy field is emitted directly in the login protocol response, and changing it does not reliably revoke an issued session or enforce server-side access denial. Accounts with any admin flags are protected and return HTTP 409. A missing account returns 404. The request is audited before the database transaction.

### Adjust account currency

POST /api/accounts/{accountId}/currency

JSON body:

    {
      "delta": 250,
      "reason": "Support grant approved in ticket 1234"
    }

- Positive delta grants currency; negative delta deducts it.
- Zero is rejected.
- Each request is limited to ±1,000,000,000.
- Reason is required and limited to 3–200 characters.
- MariaDB transaction locks and reads the currency column, validates unsigned 32-bit bounds, and updates only the balance.
- Success returns the new balance. Missing account returns 404; an underflow/overflow returns 409.

PowerShell example:

    $Body = @{
        delta = 250
        reason = "Support grant approved in ticket 1234"
    } | ConvertTo-Json

    Invoke-RestMethod "$Base/api/accounts/42/currency" -Method Post -Headers $Headers -ContentType "application/json" -Body $Body

### Remove a member from a group

POST /api/groups/{groupId}/members/{characterId}/remove

JSON body:

    {
      "reason": "Group moderation action approved"
    }

The target must be online and currently belong to the specified group. The server moves the player into a new private group and uses the existing GroupService protocol notifications for the departing player and remaining members. The operation is audited before execution. A missing group or offline player returns 404; a membership mismatch returns 409.

### Update user room settings

PUT /api/rooms/{identifier}/settings

JSON body (all settings are optional, but at least one must be supplied):

    {
      "isMuted": true,
      "isPrioritized": false,
      "sexAllowed": false,
      "visibilityRestricted": true,
      "slowmodeSeconds": 5,
      "reason": "Moderation policy update"
    }

Slowmode is limited to 0–3600 seconds. The operation changes only the supplied fields, records the requested values and reason in the audit log before mutation, and returns the resulting settings. Permanent configuration-owned rooms are protected and return HTTP 409; a missing room returns 404.

### Close a user room

POST /api/rooms/{identifier}/close

JSON body:

    {
      "reason": "Moderation action approved"
    }

The operation is audited before execution and delegates to the existing UserRoomService close lifecycle so occupants receive the normal room-closed notification. Permanent configuration-owned rooms are protected and return HTTP 409; a missing room returns 404. The audit entry stores the room identifier in its reason field (targetId is 0 for this non-numeric target).

### Disconnect online player

POST /api/players/{characterId}/disconnect

JSON body (reason optional, maximum 200 characters):

    {
      "reason": "Repeated protocol abuse"
    }

The operation uses the normal player kick/offline lifecycle rather than directly closing the socket.

## Operational notes

- The final web UI design is intentionally deferred until the owner supplies the visual reference.
- TCP probes confirm that a port accepts a connection; they do not prove successful login, game protocol compatibility, or database-backed gameplay.
- Audit data is append-only JSONL with bounded rotation. The audit viewer reads the active file and retained backups in chronological order, returning the latest requested entries. Audit files may contain account/character identifiers and administrative reasons; protect the peppersprayData/management directory with Windows filesystem permissions and backups.
- Do not expose port 8050 through router forwarding, reverse proxies, or public firewall rules.
- This document describes implemented source routes; the current branch has not yet completed its consolidated build/runtime test pass.


### Management host shutdown

The main process registers a Ctrl+C handler and a process-exit fallback for the management host. On either path, the host is stopped with a bounded five-second timeout and disposed; repeated shutdown signals are idempotent. This is a scoped lifecycle improvement for the management HTTP host. The legacy Core, Login and Watson REST listeners do not yet expose coordinated cancellation/disposal contracts, so this must not be interpreted as full graceful shutdown of every server subsystem.


### REST listener shutdown

The main process requests the Watson REST listener to stop on Ctrl+C and process exit, alongside the CoreServer and LoginServer TCP accept loops. This is a bounded lifecycle request only; in-flight REST request draining and disposal semantics still require runtime verification against the pinned Watson 2.1.7 package.


### Shutdown behaviour

On CoreServer shutdown, new accepts are stopped before authenticated online players are passed through the normal kick/logout lifecycle. The process waits up to 12 seconds for those termination operations. This is not yet a full drain of unauthenticated TCP sockets or LoginServer clients; shutdown verification remains pending.


### LoginServer shutdown

LoginServer tracks accepted sockets independently of authentication state. On shutdown it prevents new client registration, stops new accepts, clears in-memory client/token lookup state, and closes all tracked client sockets. This is immediate socket termination; no new game-protocol message is introduced and no graceful login-response drain is claimed.


LoginServer token registration is rejected once shutdown begins or if the client is no longer tracked as active. Token-based outbound emits are also blocked after shutdown starts, preventing late in-memory re-registration/use during teardown.


### CoreServer shutdown connection tracking

The CoreServer listener tracks accepted sockets separately from authenticated players. After the accept gate closes and the existing authenticated-player drain completes, all remaining tracked sockets are closed, including unauthenticated connections. This is immediate socket closure and does not add a protocol shutdown message.


CoreServer and LoginServer listener creation is now serialized with each component's shutdown gate. This prevents a late Listen call from binding a new TCP listener after Stop has already run.


### Background maintenance shutdown

CoreServer shutdown signals the three ChatManager maintenance watchdogs (player inactivity, expel-record cleanup, dangling-room cleanup). They use interruptible waits and exit when signalled. The current implementation does not join those worker threads; full process-wide thread completion remains a runtime-verification item.


ChatManager now retains the three watchdog thread handles, signals them to exit, and waits for them using one shared six-second deadline. If a worker is still blocked at the deadline, shutdown logs the worker name and proceeds.


The process shutdown coordinator stops the management web host first, followed by CoreServer, LoginServer, and REST API. The sequence is idempotent and continues to later services if an earlier stop step throws. It also runs when the main listener race exits or fails.


### Coordinated shutdown order

The process shutdown coordinator closes ingress in this order: management web host, REST API, LoginServer, then CoreServer. This stops new administrative, REST and login requests before CoreServer drains authenticated players through the normal logout/persistence path. Each step is isolated, the coordinator is idempotent, and it also runs when the main listener race exits or fails. ChatManager joins its three watchdog threads against a shared six-second deadline and logs any worker that exceeds it.

**Validation:** source inspection only; no build, automated tests or live shutdown exercise has been run.


### MariaDB shutdown admission

MariaDB is the final step in the process shutdown coordinator. The service first stops accepting new database work under its existing reader/writer lock. The shutdown call waits for active reads and write transactions to leave their connection scopes; subsequent database operations, including the management health probe, fail closed before opening a connection. The synchronization lock is not disposed, allowing late callbacks to receive a deterministic shutdown exception.

This does not cancel an SQL command already executing. Existing MySqlConnector connection and command timeouts still apply, and in-flight REST handler behaviour must be checked in the consolidated runtime test stage.

**Validation:** source inspection only; no build, automated tests or MariaDB runtime checks have been run.


### MariaDB health probe contention

The authenticated `GET /api/database` probe waits up to one second to acquire the database operation lock. If application reads or a write transaction currently hold the lock, it returns `state: busy` with elapsed time and timestamp instead of waiting behind application work. Once admitted, it performs a read-only `SELECT 1` and never returns connection strings, credentials or raw exception messages.

The one-second bound applies to lock acquisition only. Connection and command execution continue to use the configured MySqlConnector timeouts. This probe is diagnostic and does not cancel or alter application transactions.

**Validation:** source inspection only; build and MariaDB runtime tests remain deferred.


### Ambiguous MariaDB commit outcomes

A write whose `COMMIT` call throws is reported internally as `CommitOutcomeUnknownException`. This does not mean the transaction definitely rolled back: a network failure can occur after MariaDB commits but before the client receives confirmation. Do not automatically replay the request. Reconcile the affected business state before deciding whether a new administrative action is required.

The transaction body still attempts rollback when its operation fails before commit. Rollback errors are logged without replacing the original operation error. No generic retry is performed for writes.


### Unknown commit result from administrative writes

For `POST /api/accounts/{accountId}/currency` and `POST /api/accounts/{accountId}/status/reset`, a commit acknowledgement failure returns HTTP 503:

    {
      "error": "database_commit_outcome_unknown",
      "accountId": 42,
      "state": "reconciliation_required",
      "automaticRetry": false
    }

The audit log records completion outcome `outcome_unknown`, not `failed`. This is important because MariaDB may have committed the transaction even though the application did not receive confirmation. Do not blindly repeat a currency adjustment. Check the account's current balance and audit history before deciding whether another adjustment is needed. The reset operation is also reported as uncertain rather than falsely described as rolled back.

This response is not a retry token or an idempotency guarantee. Reconciliation is manual until a durable idempotency workflow is implemented.


## Currency adjustment idempotency

`POST /api/accounts/{accountId}/currency` requires the `Idempotency-Key` request header. Supply a unique printable-ASCII key between 16 and 128 characters and reuse exactly the same key when retrying the same logical operation.

- Same key + same account, delta and reason: returns the stored original balance; the delta is not applied twice. The response has `idempotentReplay: true` and `state: "replayed"`.
- Same key + different request payload: HTTP 409 `idempotency_key_reused_with_different_request`.
- Missing or invalid key: HTTP 400 `idempotency_key_required`.
- An unconfirmed COMMIT still returns HTTP 503. Retrying with the **same key and unchanged payload** is safe: if the first transaction committed, the stored result is returned; if it rolled back, the operation can be executed.

The raw idempotency key is not stored; only its SHA-256 digest and a payload digest are persisted. Apply `database/migrations/002_management_idempotency.sql` after the initial schema migration before using this updated endpoint. Idempotency records are retained indefinitely for now; do not delete them without an explicit retry-retention policy.

This protection currently applies only to currency adjustment, not to login-status reset or other management actions.


## Login-status reset idempotency

`POST /api/accounts/{accountId}/status/reset` also requires the `Idempotency-Key` header (16–128 printable ASCII characters). Reuse the same key and unchanged account/reason when retrying. An identical replay returns `idempotentReplay: true`; a key reused with a different operation or payload returns HTTP 409 `idempotency_key_reused_with_different_request`. Missing or invalid keys return HTTP 400 `idempotency_key_required`.

The currency and status-reset operations share the durable MariaDB ledger. Migration 002 must include `OperationType` and `ResultState` as currently defined in the repository. If an earlier migration draft was already deployed, stop and prepare a forward schema migration rather than rerunning CREATE TABLE.


## Operation outcome lookup

After a timeout or an HTTP 503 `database_commit_outcome_unknown`, an administrator can inspect the durable ledger without repeating the mutation:

`GET /api/operations/status`

Send the original `Idempotency-Key` in the request header. The endpoint is protected by the same management API token as other `/api/*` routes.

- `state: "completed"`: the transaction committed and the stored result is available.
- `state: "pending"`: a ledger row exists without a completion marker. With the current transaction design, a normal in-flight transaction is not visible to this read; a committed pending row indicates an invariant violation or manual database intervention and must not be replayed automatically.
- `state: "not_found"`: no committed ledger row exists. This alone is not proof that the original request is no longer executing. Retry only after the original request has terminated, and use the exact same key and payload.
- Currency results include the original balance and delta. Status-reset results include the account and operation type.

The endpoint returns only the digest-matched operation summary, never the raw key or request payload.


## Completion-audit write failures

For the idempotent account currency and login-status-reset operations, a failure to append the completion event to the JSONL audit file is reported separately as HTTP 503 with `error: "operation_completed_audit_write_failed"`. The response states that the database operation completed (or was replayed), includes the committed currency balance for currency adjustments, and sets `reconciliationRequired: true`. It does not claim that the database mutation failed and does not request an automatic retry. The append failure is also written to the process log. The initial `requested/pending` audit event remains fail-closed: if it cannot be written, the mutation is not dispatched.


## HTTP request resource limits

The management Kestrel listener is bound to IPv4 loopback and applies a 64 KiB maximum request body, a 10-second request-header timeout, and a 30-second keep-alive timeout. The current management API accepts only small JSON command bodies; requests exceeding the body limit are rejected by Kestrel before endpoint execution. These limits do not alter the game TCP protocol or REST listener.
