# ADR-001: How the broadcast is produced and delivered

- **Status:** Accepted for the demo (Option B). The hybrid (Option H) is the documented production path.
- **Date:** 2026-12-13

## Context
The brief asks for one central broadcast that every branch connects to, playing "the same song in the same period, minimizing delay", and verified by opening a link on two or more devices.

## Options considered
| Criterion | A: Icecast + Liquidsoap stream | B: Synchronized timeline (files from CDN) | H: One engine, Icecast + timestamped HLS |
|---|---|---|---|
| Sync between devices | 1–10 s, uncorrected (client buffers differ) | ~50–250 ms (clock sync + drift control) | ~100–300 ms (wall-clock aligned HLS) |
| Network drop | Silence, then rejoins at a new offset | Keeps playing prefetched tracks, then resyncs | A 15–20 s buffer, then realigns |
| Single audio signal | Yes | No (one authoritative timeline) | Yes |
| Hosting | Always-on VM with high egress | Any small web host + object storage | Always-on VM with high egress |
| Free-tier fit | Oracle VM only | Render + Neon + R2 | Oracle VM only |

Facts that decided it:
- More than 90 % of Icecast listener delay comes from the client buffer, which browsers do not let you control.
- Render's free tier allows 5 GB/month of outbound bandwidth, about 87 listener-hours at 128 kbps, so it cannot host a stream.

## Decision
**Option B** for the assessment demo, because of the project's constraints: $0, simple, and a public URL. It also gives the tightest sync on the evaluators' two-device test, and playback survives a sleeping server.

## Consequences
- The broadcast is "one authoritative timeline", not one audio signal. The docs and the UI say so honestly.
- No `.mp3` stream URL for VLC or hardware players.
- **Production evolution (H):** the ASP.NET API stays as the control plane. A Liquidsoap engine on a small always-on VM pulls `next track` from the API, applies crossfade and loudness normalization, and outputs Icecast (`/live.mp3`) plus HLS with `EXT-X-PROGRAM-DATE-TIME`. Web players align to `serverNow − L`. The domain model (programs, operating hours, skip/pause, audit) is unchanged.
