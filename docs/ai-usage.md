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
