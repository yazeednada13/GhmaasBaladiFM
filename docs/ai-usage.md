# AI Tools Usage

The brief requires documenting which AI tools were used, how, and with which prompts. This log is kept up to date throughout the project.

## Tools
| Tool | Used for |
|---|---|
| **Claude Code** (Anthropic, Claude Opus 5.5) in the Claude desktop app | Requirements analysis, architecture planning, research on current platform limits, code generation, tests, documentation |

## How the work was driven
1. **Analysis first, in plan mode.** No code until the analysis and plan were reviewed and approved.
2. **Decisions challenged by the developer.** The AI's first architecture was questioned and revised twice. That process is recorded in the ADRs.
3. **Verification over claims.** Every phase ends with builds, tests and a report of what was and wasn't verified.

## Prompt log
### 1. Project initialization and architecture planning
> "Act as a Senior Software Architect, Senior ASP.NET Core Developer, Senior Frontend Engineer, and Creative UI/UX Designer … analyze the attached project requirements … Start in Plan Mode … Do not implement anything yet."

Result: a full analysis (requirements, workflows, ERD, API, creative and motion direction, cloud and testing strategy, roadmap). The AI found that the PDF's deadline had passed and that **.NET 9 had reached end of support on 10 Nov 2026**, and recommended .NET 10 LTS, which was approved.

### 2. Challenging the broadcast architecture
> "I want to ensure we are building a genuine centralized Internet Radio System, not simply multiple independent players … Provide a deeper architectural comparison between Icecast/Liquidsoap streaming and synchronized playlist playback … investigate a hybrid."

Result: a researched comparison covering sync accuracy, network behaviour, hosting limits and complexity → [ADR-001](decisions/ADR-001-broadcast-delivery.md).

### 3. Re-prioritizing for a free assessment demo
> "This project is a technical assessment … 100% free deployment, simplicity, accessibility … Do not assume Oracle Cloud or any paid infrastructure is necessary."

Result: the free-platform comparison and cost guardrails → [ADR-002](decisions/ADR-002-free-deployment.md). Render's 5 GB/month bandwidth limit ruled out hosting a real stream for free, so Option B was chosen and the hybrid was documented as the production path.

### 4. Phase 0: foundations
> "Approved — implement in phases, verify each phase before moving on."

Result: repository structure, .NET 10 solution skeleton (health endpoints, SPA hosting), React + Vite + Tailwind frontend, multi-stage Dockerfile, GitHub Actions CI with a container smoke test.

### 5. First deployment
> "make it" · "yes deploy it"

Result: the Render web service (Docker, Frankfurt, free plan, health check `/health/live`, deploy only after CI passes) was configured through the browser and deployed. The live URL was then checked for the SPA, health endpoints, ProblemDetails 404s and compressed assets. The developer signed in to each service themselves; the AI never handled credentials.

### 6. Phase 1: domain and broadcast timeline
> "Start Phase 1"

Result: the domain model and the broadcast timeline rules (publish at the track boundary, skip, pause/resume, operating hours across midnight and DST), with 102 unit tests including a randomized property check over 2,000 instants. To check that the tests really guard the logic, two deliberate bugs were introduced into the timeline code. The tests caught both (6 and 5 failures), and the code was then restored.

### 7. Phase 2: persistence, API, auth and real-time
> "start all phases and after each phase commit and push that"

Result: EF Core 10 on PostgreSQL (snake_case, jsonb snapshots, `xmin` optimistic concurrency, initial migration), per-aggregate repositories with a unit of work, application services returning `Result<T>` mapped to RFC 9457 problem details, FluentValidation with field-level errors, ASP.NET Identity cookie auth (Admin / read-only Viewer), a custom-header CSRF check, rate limits, an audit log, a SignalR hub for timeline pushes and player heartbeats, and startup migration plus seeding. Tests: 20 application tests with in-memory fakes, and HTTP-to-PostgreSQL integration tests that run on a Testcontainers database in CI (CI fails rather than skips them).

**Corrections and reviews the developer should know about:** the AI noticed that EF Core loads a station's programs in an unspecified order, so it changed the domain to sort by sequence itself instead of relying on load order. It also caught that the non-root container user could not create the local media folder, which would have crashed the app at startup, and fixed the Dockerfile.

### 8. Phase 3: audio storage and the bundled music library
Result: Cloudflare R2 storage (S3 API, chosen automatically when its settings are present, local disk otherwise), an upload endpoint that identifies audio by its bytes and measures MP3/AAC durations exactly by counting frames, size limits that keep R2 inside its free tier, and an original music library: six instrumental pieces in Arabic maqamat synthesized by `tools/music/generate.mjs` (plucked-string physical model, darbuka rhythms), released CC0 so there is no copyright risk. On a fresh database the app builds the main playlist and puts it on air by itself.

**Review notes:** CI's real-PostgreSQL tests caught a bug: a `[Produces("application/json")]` attribute had been overriding the `application/problem+json` content type on every error response. When ffprobe and the frame counter disagreed about an AAC file, the frame count matched the known source length, so the frame counter was kept.

### 9. Phases 4–5 and 7: player, admin console, hardening
> "Do not perform in-depth testing that consumes too much time … ensure the front end remains exactly as it is … and complete the remaining phases."

Result: the synchronized player engine and `/live` page, the admin console, security headers (CSP and others), no public source maps, and the operations guide, challenges and README. Following the developer's instruction, the landing page was kept unchanged (only a link to the player was added), new pages reuse its colours and type, and the Phase 6 creative redesign was dropped. Verification was limited to lint, type checks, unit tests and CI's PostgreSQL integration tests.
