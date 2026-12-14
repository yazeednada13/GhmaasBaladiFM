# ADR-002: Free deployment platform

- **Status:** Accepted
- **Date:** 2026-12-13

## Context
The deployment must cost $0, be simple to operate, give evaluators a public URL, and be reliable enough for an assessment.

## Decision
| Need | Choice | Key free-tier limits (verified Dec 2026) |
|---|---|---|
| App (API + SPA, one Docker image) | **Render** free web service, Frankfurt | Sleeps after 15 min idle; 750 instance-hours/month; **5 GB/month bandwidth**; ephemeral disk; WebSockets supported |
| Database | **Neon** Postgres free | 1 GB/project; 100 CU-hours/month; scales to zero after 5 min; no expiry |
| Audio | **Cloudflare R2** | 10 GB storage; 1M writes / 10M reads per month; **$0 egress**; `r2.dev` URL is rate-limited |
| Keep-alive | **cron-job.org** | GET `/health/live` every 10 min (one service ≈ 744 h/month) |
| CI | **GitHub Actions** | Free for public repos |

Rejected: Render Postgres (expires after 30 days), Supabase (pauses after ~7 days idle; kept as a storage fallback), Azure App Service F1 (60 CPU-min/day, unreliable WebSockets), Fly.io and Railway (no ongoing free tier), Google Cloud Run (needs a billing account; more setup).

## Cost guardrails
- **No payment method on Render.** Without one, exceeding a limit suspends the service instead of billing it.
- **R2:** Cloudflare may ask for a payment method for verification. Keep the library under ~1 GB on the Standard storage class (not Infrequent Access), have the upload API enforce a library size cap, and set a billing notification.
- **Neon** never bills on the free plan.
- Audio never passes through Render; static assets are fingerprinted, pre-compressed and long-cached.

## Consequences
- One URL, one deploy, same-origin cookie auth, no CORS (except the R2 bucket, for the Web Audio analyser).
- EF Core migrations run at startup behind `Database:RunMigrationsOnStartup`. This is safe with a single instance; a production setup would run a migration bundle as a separate step.
- If the pinger misses, the first request can take about a minute. The player shows a branded "waking up" state, and music that is already playing continues.

## Update after deployment
- Keep-alive moved from cron-job.org to a scheduled GitHub Actions workflow (`.github/workflows/keep-alive.yml`): same 10-minute ping, no extra account.
- R2 is not configured yet: the bundled music is served from the instance disk, which is enough for the assessment. Configure R2 before relying on uploads.
