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

Result: the synchronized player engine and `/live` page, the admin console, security headers (CSP and others), no public source maps, and the operations guide, challenges and README. Following the developer's instruction at that point, the landing page was kept unchanged and the Phase 6 creative redesign was deferred (it was done later, see steps 12–13). Verification was limited to lint, type checks, unit tests and CI's PostgreSQL integration tests.

### 10. Production fixes after the first real test
> "Done, check it" · "Saved, check again"

The developer entered the database connection string and admin credentials in Render themselves; the AI never saw or typed them. The AI then tested the live site in a browser and found two production bugs that the tests had missed: audio files returned 404 (middleware order) and the read-only console could not load history and hours (combined authorization policies). Both were fixed with a regression test each ([challenges](challenges.md) 13–14).

### 11. Prioritising what was skipped
> "اعطيني الاشياء الي عملت عليها سكيب ورتبلي اياها حسب الاولوية" (list what you skipped, by priority)

The AI listed 14 skipped items by priority. The developer chose: 24-hour opening for the review period, landing copy, a keep-alive ping (GitHub Actions, no new accounts), a two-device check, fonts matching the Ghmaas menu lettering, the Jordanian identity, and drag-and-drop ordering plus track editing in the console. The AI declined to upload commercial Jordanian songs because of copyright and explained the legal options. It verified the core sync behaviour live: stopping a device and rejoining 20 s later jumps to the broadcast position, not to where it stopped.

### 12. First creative redesign
> "اعتبر نفسك خبير UI/UX وخبير فرونت ايند … اجعلها اكثر جمالية وموشن اكثر … تراث وهوية اردنية وشماغ وعلم" (act as a UI/UX and front-end expert: more beauty, motion, Jordanian heritage, shemagh and flag)

Using the front-end design skill, the AI rebuilt the home page and the player around a vintage radio: tuning across Jordanian cities, a map of the branches, the shared-playhead phones, landmark art, the shemagh and sadu patterns, the flag and Marhey brush lettering. Checked on desktop and a 375 px phone viewport; CI caught a test-environment issue (`matchMedia` missing in jsdom) that was then guarded.

### 13. The radio counter scene, the official logo and the characters
> "صمملي صفحة الراديو بشكل اجمل واحترافي … الشماغ مش زابط … حط شعار غماس الاصلي … شخصيات الي بعلموا اعلانات غماس بلدي 2D … اشياء من المنيو كسنيكرات متحركة" (a better radio page, a correct shemagh, the original logo, 2D characters like the ones in the Ghmaas ads, animated items from the menu)

- **Logo:** the AI would not redraw the logo from memory and asked for the original file; the developer added it and it is used unchanged.
- **Characters:** two original 2D nashama (not copies of the ad actors) in red shemagh, agal and thobe, built from separate SVG parts so they dance on the beat only while music plays, with Jordanian sayings in speech bubbles.
- **Menu art:** wrap, fries, garlic sauce, a can, the saj with steam and fire, and kebab, all drawn in code.
- **Shemagh:** the pattern was redrawn as the real diamond net.
- **Verification:** checked in the browser on desktop and phone sizes while music played. Two layout bugs were found and fixed before release: the characters were hidden behind the counter, and they lost their shemagh on phones ([challenges](challenges.md) 18). The deployed bundle and the logo were then confirmed on the live site.

## What was not verified
- A test with two physical phones side by side (the sync was verified with browsers and server measurements).
- Drag-and-drop ordering and track editing while signed in as admin.
- The pages on real phones (only phone-sized browser viewports) and with reduced motion turned on.

### 14. Dayparts, menu stickers and a clear stop button
> "المشروع الكبير اصلا فيه تقسيم للوقت: اول ساعتين فيروز، بعدها نغمات، بعدها اغاني هادية، بعدها هجيني وجوبي، وبعدها بنرجع رايق … كبسة التوقيف صغيرة وتحت … خذ من المنيوم صور الاكل وحلهم لستيكرات" (the real product splits the day into dayparts; the stop button is small; turn the menu photos into stickers)

- **Dayparts:** five dayparts in Amman time, each with its own playlist, and a background scheduler that publishes the right playlist when a daypart starts. The switch waits for the current song to end, so every branch changes together. Tested with unit tests (including the daypart that crosses midnight) and an API test. Checked on the live site: at 05:25 Amman time the scheduler put "رايق" on air and the next song came from that playlist.
- **Songs:** the AI did not download commercial songs (Fairuz and others are copyrighted). Each daypart plays the bundled original music until licensed songs are added to its playlist, with no code change.
- **Stickers:** the developer chose to take the meal photos from the restaurant's own Instagram menu highlight. The AI opened it in the browser with the developer's session, downloaded the four menu images, and cut nine meals into stickers with their names, avoiding the price tags.
- **Layout:** one big play/stop button on the counter, a "برنامج اليوم" strip, and the table-like shape in the skyline removed. A positioning bug (stickers had both `relative` and `absolute`) was found in the browser and fixed before release.

### 15. Real branches, daypart previews, real-song folders, and tests from several places
> "بدي تعمل المعلومات اشياء حقيقية … كيف بدي اجرب كل فترة واسمع شو فيها؟ بدي اغاني حقيقية. اعمل تيست للتزامن باكثر من مكان. تيست للدروب اند دراغ بالادمن"

- **Real data:** the developer supplied the three branches (address, hours, rating, what each is known for). They replaced the invented cities on every page and are seeded into the database. The dayparts now start at the earliest real opening (10:00).
- **Hearing each daypart:** a preview button on every daypart plays its songs on the device only, labelled as not being the broadcast.
- **Real songs:** the AI again did not download copyrighted songs. It added a folder per daypart (`src/GhmaasBaladi.Api/seed-music/dayparts/`): songs the restaurant supplies there go on air by themselves, and the README warns that the repository is public.
- **Sync from several places:** `tools/sync-check` simulates a branch player. Run at the same moment from Amman and from three GitHub machines, all four named the same song and the same millisecond for five shared instants, after correcting clock errors of up to 5.1 s (the developer's PC). See the README table.
- **Drag and drop:** component tests drag a song in the playlist editor, check the new order on screen and the order sent to the server, and check that a read-only viewer cannot drag. The first run caught a test that was reading the previous test's page (missing cleanup), not a bug in the console.

