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
cron-job.org ─ every 10 min ─► /health/live
GitHub push ─► Actions CI ─► Render auto-deploy (after checks pass)
```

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
