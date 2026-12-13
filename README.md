# غماس بلدي FM — Ghmaas Baladi FM

A centrally controlled online radio for the Ghmaas Baladi restaurant branches: **one broadcast, the same song at the same moment in every branch**, managed from a single admin console.

> Prototype prepared for the CDR Group technical assessment.

## Live demo
**https://ghmaas-baladi-fm.onrender.com** (Render free tier, Frankfurt)

| Page | What to do |
|---|---|
| `/live` | The branch player. Open it on **two or more devices**, tap **شغّل الراديو** on each: they play the same song at the same position. "تفاصيل المزامنة" shows each device's measured drift in milliseconds. |
| `/live?branch=AMM-01` | The same player, registered as a specific branch (links are listed in the admin console). |
| `/admin` | The control room. Opens **read-only without any login**, so it can be shared as a plain link; changes require the admin sign-in. |

The free instance sleeps after 15 minutes without traffic, so the first request after a quiet period can take about a minute. Music that is already playing does not depend on the server.

### Testing sync on two devices
1. Open `/live` on two phones (or a phone and a laptop) and start both.
2. Both show the same track and progress; the green dot means the device is within 150 ms of the broadcast.
3. Sign in to `/admin` → **البث** → **تخطي الأغنية**: both devices switch together within about a second.
4. **المراقبة الحية** lists every connected device and its drift.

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
| Frontend | React 19, TypeScript, Vite, Tailwind CSS v4, SignalR client |
| Hosting | Render (Docker), cron-job.org keep-alive |
| CI | GitHub Actions |

## Repository layout
```
src/        .NET solution (Domain, Application, Infrastructure, Api)
tests/      .NET test projects
web/        React frontend (built into the API's wwwroot in the Docker image)
tools/      Music generator for the bundled CC0 library
docs/       Architecture, operations guide, challenges, AI usage, decisions (ADRs)
```

## Run locally
Prerequisites: .NET 10 SDK, Node.js 22.22+ (24 LTS recommended), a PostgreSQL database (a free Neon branch works).

```bash
# Configure secrets once (never committed)
dotnet user-secrets --project src/GhmaasBaladi.Api set "ConnectionStrings:Database" "<postgres connection string>"
dotnet user-secrets --project src/GhmaasBaladi.Api set "Database:RunMigrationsOnStartup" "true"
dotnet user-secrets --project src/GhmaasBaladi.Api set "Seed:Admin:Email" "<email>"
dotnet user-secrets --project src/GhmaasBaladi.Api set "Seed:Admin:Password" "<password>"

# API on http://localhost:5080 (migrates, seeds the station and the bundled music, goes on air)
dotnet run --project src/GhmaasBaladi.Api

# Frontend with hot reload on http://localhost:5173
cd web && npm install && npm run dev
```

All settings are listed in [`.env.example`](.env.example).

Tests:
```bash
dotnet test --solution GhmaasBaladiFM.slnx   # database tests need Docker or GHMAAS_TEST_POSTGRES
cd web && npm test
```

## Documents for the assessment
| Deliverable | Where |
|---|---|
| Technical explanation and cloud architecture | [`docs/architecture.md`](docs/architecture.md), [`docs/decisions`](docs/decisions) |
| Operations guide | [`docs/operations-guide.md`](docs/operations-guide.md) |
| Challenges and solutions | [`docs/challenges.md`](docs/challenges.md) |
| AI tools, prompts and steps | [`docs/ai-usage.md`](docs/ai-usage.md) |

## Music
The bundled library is six original instrumental pieces in Arabic maqamat, synthesized by [`tools/music/generate.mjs`](tools/music/generate.mjs) and released under CC0, so it can be broadcast without any licensing risk. Uploaded tracks must record their license source.

## Known limitations (free tier)
- Render free sleeps when idle; a keep-alive ping every 10 minutes avoids cold starts.
- Until Cloudflare R2 is configured, audio is stored on the instance's disk and served by the API. The bundled music is restored automatically after a restart, but uploaded tracks are not, so configure R2 before uploading.
- Sync is a synchronized timeline, not an Icecast stream; see [ADR-001](docs/decisions/ADR-001-broadcast-delivery.md) for the production path.
