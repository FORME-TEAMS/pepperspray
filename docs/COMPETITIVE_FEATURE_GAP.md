# Competitive feature gap review — 2026-12-23

Scope: compare publicly accessible 3DXChat update information with the Pepperspray server implementation and roadmap. This is a feature-direction review, not a claim that the two products share source code or protocol internals.

## Evidence and limits

- The official 3DXChat updates index announces **3DXChat 3.4 Live** on 2026-10-28, but its public summary does not enumerate server architecture or protocol changes: https://3dxchat.com/updates.html
- The official account/renewal page describes 3.4 content as new face shapes, makeup, hair, clothes, animations, 137 gifts and fixes: https://3dxchat.com/renew.html
- The 3DXChat Store is explicitly an independent marketplace, not affiliated with the game developers. Its post says 3.4 beta opened on 2026-10-10 and directs readers to Discord for the detailed notes: https://3dxchatstore.com/3dxchat-game/3dxchat-3-4-beta-is-live/
- Publicly indexed 3.3 release notes (2026-03-04, batch 463) list automatic reconnect, loading recent World/Local messages on login, up to 2x faster location loading attributed to avatar-loading optimization, spawn-area collision changes, and fixes for chat history persistence and group-chat creation: https://3dxchatstore.com/3dxchat-game/released-notes-on-3-3-version/
- The March 8, 2026 update highlights summarize the same reconnect, loading, performance and quality-of-life areas: https://3dxchatstore.com/3dxchat-game/update-highlights-%E2%9C%A8/

The detailed 3.4 patch notes are linked to Discord and were not publicly readable through the accessible sources during this review. Therefore no specific 3.4 server-side feature is asserted.

## What matters to Pepperspray

| 3DXChat published feature / issue | Server relevance | Pepperspray comparison | Roadmap decision |
|---|---|---|---|
| Automatic reconnection after network loss (3.3) | High: token/session ownership, duplicate connections, resume semantics, re-authentication and stale-session cleanup | LoginServer token reconnect is already serialized and single-owner; ChatManager/PlayerHandle login/logout transitions are guarded. Full client reconnect and restoration of gameplay state are not proven end-to-end. | P0: define and test reconnect contract with real client; test abrupt TCP loss, reconnect race, duplicate token, expired token, reconnect during shutdown, and restoration of room/group state. |
| Load recent World and Local chat on login (3.3) | High: persistence, bounded history query, ordering, access scope, replay protocol and database load | Current roadmap/code review does not show a complete persistent recent World/Local history replay feature. Offline private messages are not equivalent to public chat history. | P0: add bounded persistent World/Local history with deterministic ordering, retention, paging/cursor and login replay; keep private/group/room history separately permission-gated. |
| Chat history sometimes not saved (3.3 fix) | High: durable writes and failure semantics | Offline-message queue and MariaDB transaction paths are hardened, but that is not proof of durable World/Local chat history. | P0: test persistence across process restart, duplicate delivery, failed transaction, retention cleanup and concurrent sends. |
| Faster location loading (up to 2x, attributed to avatar loading code) | Mostly client/rendering; server still affects snapshot size, avatar/character reads and fan-out | Do not treat the advertised client-side shader/avatar loading work as a server feature. Pepperspray has MariaDB/cache lifecycle work, but no measured server-side room-entry benchmark yet. | P1: instrument room-entry time, character/profile query count, payload bytes and fan-out; optimize only from measured bottlenecks. |
| Spawn-area anti-stacking / collision changes | Mostly client physics/collision; server may need authoritative spawn assignment and capacity rules | No claim of equivalent client collision behavior: this repository is server-side. Room/lobby membership consistency is being hardened. | P1: specify spawn assignment only if supported by the game-client protocol; test concurrent joins and spawn allocation, avoid pretending server code can replace client collision physics. |
| Group-chat creation input and stale offline actions fixes | Mixed: client UX plus server-side validation and live-session authorization | Server parsers reject malformed group/room/chat requests; group IDs and joins have idempotency protections. Client menu behavior is outside this server repository. | P1: test stale/offline targets, group membership changes during send, duplicate create/join, leave/kick races and authorization revalidation. |
| 3.4: 137 gifts, new animations and avatar appearance options | Mostly content/client; gifts require server catalog, ownership, currency transaction and notification correctness | Pepperspray already has MariaDB-backed gift transactions and administrative currency paths. No matching 3.4 asset catalog or client animation/appearance system is implied by server code. | P2: keep gift ledger/catalog/ownership and currency operations atomic and audited; do not copy proprietary assets or assume client-side features belong in the server. |

## Updated implementation order

1. **P0 — Reconnect and session recovery:** keep existing token ownership protections; add deterministic integration coverage for network loss/reconnect, token expiry, duplicate sessions, session restoration and shutdown races.
2. **P0 — Persistent recent World/Local chat:** storage schema, retention, ordered history query, bounded replay on login, privacy/access boundaries and restart tests.
3. **P1 — Group/room consistency:** stale targets, membership transitions, concurrent create/join/leave/kick/close and delivery after disconnect.
4. **P1 — Performance baselines:** measure room entry, character snapshot size, DB query count, message fan-out and reconnect latency before optimization.
5. **P2 — Gift economy integrity:** catalog/ownership consistency, idempotent purchases/gifts, audit trail and transactional currency deduction.
6. Client-only appearance, animation, shader, material and collision behavior belongs to a future client project; do not mark it as server work.

## Current server readiness interpretation

The approximate 83% readiness estimate remains unchanged by this research. The review identifies missing or unverified parity work, rather than completed features. In particular, automatic token handoff already has server-side foundations, but a full client reconnect/resume scenario and recent public-chat history replay remain unverified/open. The 3DXChat 3.4 public summary is insufficient to infer any undisclosed backend architecture.
