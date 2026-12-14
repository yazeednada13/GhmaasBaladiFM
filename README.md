# غماس بلدي FM — Ghmaas Baladi FM

A centrally controlled online radio for the Ghmaas Baladi restaurant branches: **one broadcast, the same song at the same moment in every branch**, managed from a single admin console.

> Prototype prepared for the CDR Group technical assessment.

## Live demo
**https://ghmaas-baladi-fm.onrender.com** (Render free tier, Frankfurt)

| Page | What to do |
|---|---|
| `/` | The home page: the station's story, the Jordan map of branches and how the sync works. |
| `/live` | The branch player. Open it on **two or more devices**, tap **شغّل الراديو** on each: they play the same song at the same position. "تفاصيل المزامنة" shows each device's measured drift in milliseconds. |
| `/live?branch=AMM-01` | The same player, registered as a specific branch (links are listed in the admin console). |
| `/admin` | The control room. Opens **read-only without any login**, so it can be shared as a plain link; changes require the admin sign-in. |

The free instance sleeps after 15 minutes without traffic, so the first request after a quiet period can take about a minute. Music that is already playing does not depend on the server.

### Testing sync from several places
Run the branch-player simulation here and, at the same time, on GitHub's servers (Actions → "Sync check from other locations" → the same instant):

```bash
node tools/sync-check/sync-check.mjs https://ghmaas-baladi-fm.onrender.com "My location" 2026-12-14T02:48:00Z
```

Every place must name the same song and second for each instant. Result on 14 Dec 2026, instant 02:48–02:52 UTC:

| Location | Clock error corrected | Uncertainty | Same song and second |
|---|---|---|---|
| Amman (local PC) | −5133 ms | ±51 ms | yes, all 5 instants |
| GitHub Linux | −18 ms | ±55 ms | yes |
| GitHub macOS | +471 ms | ±73 ms | yes |
| GitHub Windows | +3 ms | ±81 ms | yes |

The worst case between two of these places is the sum of their uncertainties (about 0.13 s); in a browser the measured drift is shown under "تفاصيل المزامنة".

### Testing sync on two devices
1. Open `/live` on two phones (or a phone and a laptop) and start both.
2. Both show the same track and progress; the green dot means the device is within 150 ms of the broadcast.
3. Sign in to `/admin` → **البث** → **تخطي الأغنية**: both devices switch together within about a second.
4. **المراقبة الحية** lists every connected device and its drift.

## How it works (summary)
- **One authoritative broadcast timeline** per station, computed by the ASP.NET Core API.
- Every branch device opens the same link. It synchronizes its clock with the server, plays the current track at the exact offset, and corrects drift continuously.
- Audio files are served as static files (from **Cloudflare R2** once it is configured, zero egress); the API itself only serves small JSON and a SignalR channel for live changes.
- Admins upload tracks, order playlists, publish to air, skip, pause and set operating hours. Changes reach all branches automatically.

Details: [`docs/architecture.md`](docs/architecture.md) · decisions: [`docs/decisions`](docs/decisions)

## Tech stack
| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 (LTS), EF Core 10, Clean Architecture, SignalR |
| Database | PostgreSQL (Neon) |
| Storage | Instance disk for the bundled music; Cloudflare R2 (S3-compatible) supported for uploads |
| Frontend | React 19, TypeScript, Vite, Tailwind CSS v4, SignalR client, hand-drawn SVG art, self-hosted fonts (Marhey, IBM Plex Sans Arabic) |
| Hosting | Render (Docker), GitHub Actions keep-alive ping |
| CI | GitHub Actions |

## Repository layout
```
src/        .NET solution (Domain, Application, Infrastructure, Api)
tests/      .NET test projects
web/        React frontend (built into the API's wwwroot in the Docker image)
            web/public/brand: the official Ghmaas Baladi logo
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

## Design
The identity is built from the restaurant and from Jordan, all drawn as code (SVG and CSS), with no stock images:
- **The official Ghmaas Baladi logo**, used as supplied (`web/public/brand/ghmaas-logo.jpg`).
- **Palette** from the shemagh and the flag: shemagh red `#C8102E`, paper `#F3E9D7`, coffee `#1E1611`, sadu gold `#C68B2C`, flag green for "in sync".
- **Type:** Marhey (a brush display face, the closest free match to the hand lettering on the Ghmaas menu) and IBM Plex Sans Arabic for text. Both are self-hosted.
- **Home page:** a vintage radio that tunes across Jordanian cities until it locks on غماس بلدي FM, a map of Jordan with threads to the branches, two phones showing the shared playhead, and a footer of landmarks (Petra, the Citadel, Jerash, Wadi Rum, Aqaba).
- **Radio page (`/live`):** a night over Amman (lit houses, the Citadel, festival lights, the moon) and a restaurant counter with a sadu runner. Two original 2D nashama in red shemagh, agal and black thobe dance only while music plays and speak Jordanian sayings. Food from the menu (wrap, fries, garlic sauce, saj, kebab) is animated on the counter.
- **Motion** is CSS only, transform and opacity, and is switched off for `prefers-reduced-motion`.

## Music
The bundled library is six original instrumental pieces in Arabic maqamat, synthesized by [`tools/music/generate.mjs`](tools/music/generate.mjs) and released under CC0, so it can be broadcast without any licensing risk. Uploaded tracks must record their license source.

## Known limitations (free tier)
- Render free sleeps when idle; a GitHub Actions workflow (`keep-alive.yml`) pings `/health/live` every 10 minutes to avoid cold starts. GitHub can delay scheduled runs, so an occasional cold start is still possible.
- Until Cloudflare R2 is configured, audio is stored on the instance's disk and served by the API. The bundled music is restored automatically after a restart, but uploaded tracks are not, so configure R2 before uploading.
- Sync is a synchronized timeline, not an Icecast stream; see [ADR-001](docs/decisions/ADR-001-broadcast-delivery.md) for the production path.
