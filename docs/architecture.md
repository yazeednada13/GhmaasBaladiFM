# Architecture

> Living document; it grows with each phase. Decisions: [ADR-001](decisions/ADR-001-broadcast-delivery.md), [ADR-002](decisions/ADR-002-free-deployment.md).

## Cloud topology
```
Branch devices / evaluators ──HTTPS──► Render web service (Docker, Frankfurt)
                                        ├─ ASP.NET Core 10 API  (/api/v1, SignalR /hubs/broadcast, /health)
                                        └─ React SPA in wwwroot (landing, /live player, /admin)
                                              │ EF Core (TLS)              │ S3 API (uploads)
                                              ▼                            ▼
                                        Neon PostgreSQL              Cloudflare R2 bucket
Players fetch audio directly from R2 ◄───────────────────────────────────┘
GitHub Actions (keep-alive.yml) ─ every 10 min ─► /health/live
GitHub push ─► Actions CI ─► Render auto-deploy (after checks pass)
```

**Current state of the demo:** R2 is supported but not configured yet, so audio is stored on the Render instance and served by the API as static files. The bundled music is restored at every start; uploaded tracks need R2 to survive a restart. Keep-alive runs from GitHub Actions instead of cron-job.org, so no extra account is needed.

## How branches stay in sync
1. The API holds one published **broadcast program** (an ordered snapshot of tracks with durations) anchored at a UTC instant.
2. For any moment, a pure domain function returns the current track and the offset into it.
3. A branch player estimates the offset between its clock and the server's (lowest-RTT sample of several `/time` calls), starts the current track at the computed position, preloads the next one, and corrects drift with small playback-rate adjustments.
4. Admin changes are pushed over SignalR and take effect at the next track boundary.

## Solution structure (Clean Architecture)
| Project | Responsibility | Depends on |
|---|---|---|
| `GhmaasBaladi.Domain` | Entities, value objects, broadcast timeline rules | — |
| `GhmaasBaladi.Application` | Use-case services, DTOs, ports (repositories, storage, notifier) | Domain |
| `GhmaasBaladi.Infrastructure` | EF Core, R2 storage, audio metadata, identity | Application |
| `GhmaasBaladi.Api` | HTTP endpoints, SignalR hub, auth, hosting the SPA | Infrastructure (composition root) |

## Domain model (Phase 1)
All broadcast rules live in `GhmaasBaladi.Domain` as pure code with no I/O, so they are unit-tested exhaustively.

| Type | Role |
|---|---|
| `Track`, `TrackLicense` | A library audio file: title, artist, server-measured duration, storage key, format, and where the right to broadcast it comes from. Tracks are archived, never deleted. |
| `Playlist` | An editable, ordered list of tracks. Editing it never changes what is on air. |
| `Branch` | A restaurant branch, identified by a short code for the live dashboard. Playback never requires one. |
| `OperatingSchedule`, `OperatingWindow` | Weekly opening hours in local time (`Asia/Amman`). Windows may run past midnight; DST is handled by the time zone rules. |
| `BroadcastProgram` | An **immutable snapshot** of a rotation (track ids + durations) anchored at a UTC instant and a start position. Every change creates a new program, so history is never rewritten. |
| `BroadcastTimeline` | Pure math for one program: which track plays at any instant, at what offset, and the list of upcoming segments. Air time only accumulates while open, so the rotation continues each morning where it stopped. |
| `StationTimeline` | Stitches the station's programs together: each is on air from its anchor until the next program's anchor or a pause. |
| `Station` | The aggregate every control action goes through. |

### Control semantics
| Action | Effect |
|---|---|
| **Publish** | Starts when the track playing now ends, so no song is cut mid-way. While closed, paused or before anything has aired, it starts from its first track at the next moment of air time. A second publish before the boundary replaces the pending one. |
| **Skip** | Immediate: the next track starts now. If a publish is waiting, skip starts the published rotation now. |
| **Pause / Resume** | Stops the broadcast; resume continues from the exact point it stopped. A publish made while paused starts on resume. |
| **Change hours** | Re-anchors the current program at its current position, so shorter or longer hours do not recompute (and jump) the past. A pending publish moves to the new end of the current track. |

### Why "segments"
A player does not ask "what is playing?" once; it receives a list of `(track, startsAt, endsAt, offsetAtStart)` segments for the next couple of hours and schedules them against the server clock. A track cut by closing time appears as two segments, the second starting at the next opening with the remaining offset. Two devices that ask at different moments receive identical segments (this is tested), which is what keeps every branch on the same song.

## Persistence and API (Phases 2–3)
- **PostgreSQL (Neon)** through EF Core 10: snake_case tables; broadcast programs stored as immutable jsonb snapshots; optimistic concurrency on `xmin`; migrations applied at startup (single instance).
- **Layers:** Domain (rules, no dependencies) → Application (services, validation, `Result<T>`) → Infrastructure (EF Core, R2, audio parsing, Identity) → Api (controllers, SignalR, security). Errors leave as RFC 9457 problem details.
- **Security:** ASP.NET Identity cookie (HttpOnly, Secure, SameSite=Strict), Admin and read-only Viewer roles, a custom-header CSRF check on every state change, rate limits on sign-in and public endpoints, lockout after 5 failures, CSP and other security headers, upload validation by content (not extension), audit log of every admin action.
- **Storage:** Cloudflare R2 over the S3 API when configured (players download directly from the public bucket), local disk otherwise.

## Player (Phase 4)
`web/src/features/player/engine/SyncPlayer.ts`: clock sync, then a 200 ms loop that keeps the audio element at the timeline position (rate nudging under 600 ms of drift, seeking above it) and preloads the next track on a second element. SignalR `TimelineChanged` triggers an immediate refetch; polling every 60 s covers a dropped connection. Heartbeats feed the live monitor.

## Main API endpoints (`/api/v1`)
| Endpoint | Access |
|---|---|
| `GET /time`, `GET /stations/main/now`, `POST /heartbeat`, hub `/hubs/broadcast` | Public |
| `POST /auth/login`, `POST /auth/logout`, `GET /auth/me` | Public / signed in |
| `GET /tracks`, `/playlists`, `/branches`, `/dashboard/live`, `/dashboard/audit`, `/stations/main/broadcast/{history,hours}` | Admin, Viewer |
| `POST /tracks` (upload), `PUT/DELETE` on playlists and branches, `PUT /playlists/{id}/items`, `POST /stations/main/broadcast/{publish,skip,pause,resume}`, `PUT …/hours` | Admin |

## Frontend
- **Routes:** `/` home page, `/live` branch player, `/admin` control room. `/live` and `/admin` are code-split and load on demand.
- **Sync engine** (`features/player/engine`) is plain TypeScript with no React; the page only renders its state, so the visual design can change without touching the sync logic.
- **Scene art** (`features/player/scene`, `shared/art.tsx`, `shared/VintageRadio.tsx`) is SVG drawn in code. Characters are built from separate parts (head, arms, body) animated with CSS keyframes, and the dance runs only while the player is in the `playing` phase (`data-playing` on the stage).
- **Fonts and assets** are served as files from the same origin, so the CSP can stay strict (`font-src 'self'`, no inline data URLs).
