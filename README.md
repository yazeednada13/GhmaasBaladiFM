# غماس بلدي FM — Ghmaas Baladi FM

A centrally controlled online radio for the Ghmaas Baladi restaurant branches: **one broadcast, the same song at the same moment in every branch**, managed from a single admin console.

> Prototype prepared for the CDR Group technical assessment. Status: **Phase 1 (domain model and broadcast timeline)**. See the roadmap below.

## Live demo
**https://ghmaas-baladi-fm.onrender.com** (Render free tier, Frankfurt).

The player, demo login and two-device sync test arrive with Phases 4–5. The free instance sleeps after 15 minutes without traffic, so the first request after a quiet period can take about a minute.

## How it works (summary)
- **One authoritative broadcast timeline** per station, computed by the ASP.NET Core API.
- Every branch device opens the same link. It synchronizes its clock with the server, plays the current track at the exact offset, and corrects drift continuously.
- Audio is served from **Cloudflare R2** (zero egress); the API only serves small JSON and a SignalR channel for live changes.
- Admins upload tracks, order playlists, publish to air, skip, pause and set operating hours. Changes reach all branches automatically.

Details: [`docs/architecture.md`](docs/architecture.md) · decisions: [`docs/decisions`](docs/decisions)

## Tech stack
| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 (LTS), EF Core 10, Clean Architecture, SignalR |
| Database | PostgreSQL (Neon) |
| Storage | Cloudflare R2 (S3-compatible) |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS v4, GSAP |
| Hosting | Render (Docker), cron-job.org keep-alive |
| CI | GitHub Actions |

## Repository layout
```
src/        .NET solution (Domain, Application, Infrastructure, Api)
tests/      .NET test projects
web/        React frontend (built into the API's wwwroot in the Docker image)
docs/       Architecture, operations guide, AI usage, decisions (ADRs)
```

## Run locally
Prerequisites: .NET 10 SDK, Node.js 22.22+ (24 LTS recommended).

```bash
# API on http://localhost:5080
dotnet run --project src/GhmaasBaladi.Api

# Frontend on http://localhost:5173 (proxies /api, /hubs and /health to the API)
cd web && npm install && npm run dev
```

Tests:
```bash
dotnet test GhmaasBaladiFM.slnx
cd web && npm test
```

## Roadmap
0. Foundations and first deploy ✓
1. Domain: broadcast timeline ← **current**
2. Persistence and API
3. Storage and content
4. Synchronized player
5. Admin console
6. Design system and creative experience
7. Hardening and documentation
