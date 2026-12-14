# Operations guide · دليل التشغيل

## For branch staff (يومياً في الفرع)
1. Open the branch link on the branch device (tablet, phone or PC connected to the speakers), e.g. `https://ghmaas-baladi-fm.onrender.com/live?branch=AMM-01`. Bookmark it or add it to the home screen.
2. Tap **شغّل الراديو** once. Browsers only allow audio that a person started, so this one tap is needed after every reload or device restart.
3. Leave the page open. Music follows the central schedule by itself: it stops at closing time and starts again at opening.
4. Keep the device plugged in, with auto-lock off (iPad: Settings → Display → Auto-Lock → Never). On a dedicated device, use Guided Access (iOS) or screen pinning (Android) to keep the player in front.

| What you see | Meaning | What to do |
|---|---|---|
| Green dot · "كل الفروع على نفس النغمة" | In sync | Nothing |
| "سكّرنا… بنرجع بكرا الصبح" | Outside opening hours | Nothing, it restarts at opening |
| "البث موقوف مؤقتاً من الإدارة" | Paused from the control room | Nothing |
| "النت فاصل…" | No connection | Check the Wi-Fi; it recovers by itself |
| No sound but a track is shown | Device volume or a sleeping tab | Raise the volume; reload and tap play |

## For content managers (غرفة التحكم `/admin`)
- **Upload** (المكتبة): MP3, AAC or M4A up to 25 MB. The license source is mandatory; only broadcast music you are licensed to play. The duration is measured by the server.
- **Build a playlist** (قوائم التشغيل): add tracks, reorder by dragging (or ↑ ↓ from the keyboard), then **حفظ الترتيب**. Saving does not change what is on air.
- **Put it on air** (البث → انشر): the new playlist starts in all branches **when the current song ends**, so no song is cut.
- **Skip** switches every branch to the next song immediately. **Pause / resume** stops and restarts the broadcast from the same point.
- **Edit a track** (المكتبة → تعديل): title, artist and license details.
- **Opening hours**: set per day, in Amman time. A closing time after midnight is allowed. While `Seed__AlwaysOpen` is `true` (the default, so reviewers can test at any hour) the station is reset to 24/7 at every start; set it to `false` to keep real hours.
- **Today's program (dayparts):** the day is split into فيروزيات الصبح 10:00 (the first two hours after the earliest opening), نغمات 12:00, أغاني هادية 15:00, هجيني وجوبي 19:00 and رايق 23:00 until the next morning (Amman time). Anyone can hear a daypart from the radio page with **اسمع الفقرة**. To give a daypart real songs, put the files in `src/GhmaasBaladi.Api/seed-music/dayparts/<folder>` (see the README there) and deploy, or edit its playlist in the console. Each daypart plays its own playlist, named `برنامج اليوم · <daypart>`. To change what a daypart plays, edit that playlist; the switch happens by itself at the start of each daypart, at the end of the current song. A manual publish holds until the next daypart. Set `Programming__Enabled=false` to switch the dayparts off.
- **Live monitor** (المراقبة الحية): connected devices, their drift, and which branches are online. **Audit log** (السجل): who changed what.
- Access: anyone with the `/admin` link can **view** the console (handy for reviewers, no account needed); only a signed-in **Admin** can change anything. Visitors see "admin" instead of account emails in the audit log.

## For the technical operator
### Deploy
Push to `main` → GitHub Actions (build, tests including PostgreSQL integration tests, Docker image) → Render auto-deploys after the checks pass. Migrations run at startup (`Database__RunMigrationsOnStartup=true`).

### Configuration (Render → Environment)
| Variable | Purpose |
|---|---|
| `ConnectionStrings__Database` | Neon connection string (`postgresql://…` URL accepted) |
| `Database__RunMigrationsOnStartup` | `true` |
| `Seed__Admin__Email` / `Seed__Admin__Password` | Admin account, created on first start |
| `Seed__AlwaysOpen` | `true` (default): broadcast 24/7 for the evaluation; `false`: use the opening hours |
| `Seed__Viewer__Email` / `Seed__Viewer__Password` | Optional read-only account (not needed: the console is viewable without login) |
| `Storage__R2__AccountId`, `…__AccessKeyId`, `…__SecretAccessKey`, `…__Bucket`, `…__PublicBaseUrl` | Cloudflare R2; when all five are set, R2 is used automatically |

Secrets live only in Render's environment and local user-secrets, never in the repository.

### Health and monitoring
- `GET /health/live`: the process is up (used by Render and the keep-alive pinger; never touches the database).
- `GET /health/ready`: the database and audio storage are reachable.
- Logs: Render → Logs (structured Serilog output).

### Common issues
| Symptom | Cause | Fix |
|---|---|---|
| First page load takes ~1 minute | Free instance was asleep | The `Keep alive` GitHub workflow pings `/health/live` every 10 min; check it is enabled under Actions (GitHub pauses scheduled workflows after 60 days without commits) |
| `/health/ready` is 503 | Database or storage unreachable | Check the Neon project and the env vars; see the logs |
| Uploaded tracks disappear after a restart | R2 not configured (local disk is ephemeral) | Configure R2, re-upload |
| Admin sign-in returns 423 | 5 wrong passwords | Wait 5 minutes |
