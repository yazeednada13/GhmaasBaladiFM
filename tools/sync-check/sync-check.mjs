// Acts like a branch player from wherever it runs, without audio:
//  1. estimates this machine's clock offset to the server (NTP style: the sample with the lowest round trip wins);
//  2. fetches the broadcast and works out which song, and which second of it, this "branch" would play at the
//     start of each of the next minutes (server time).
// Run it in several places at once and compare: every place must name the same song and second for the same
// minute. The remaining difference between two places is bounded by their clock-offset uncertainties (half of
// each one's best round trip), which the report prints.
//
// Usage: node tools/sync-check/sync-check.mjs [base-url] [location-label] [first-instant-iso]
const base = process.argv[2] ?? 'https://ghmaas-baladi-fm.onrender.com'
const location = process.argv[3] ?? process.env.SYNC_LOCATION ?? 'local'

async function sampleClock(count = 15) {
  let best = null
  for (let i = 0; i < count; i++) {
    const t0 = performance.timeOrigin + performance.now()
    const res = await fetch(`${base}/api/v1/time`, { cache: 'no-store' })
    const { serverTimeMs } = await res.json()
    const t1 = performance.timeOrigin + performance.now()
    const rtt = t1 - t0
    const offset = serverTimeMs - (t0 + t1) / 2
    if (!best || rtt < best.rtt) best = { rtt, offset }
  }
  return best
}

const clock = await sampleClock()
const serverNow = () => performance.timeOrigin + performance.now() + clock.offset
const now = await (await fetch(`${base}/api/v1/stations/main/now`, { cache: 'no-store' })).json()

// Every place must be asked about the same instants: pass one (ISO, server time) as the third argument or SYNC_AT.
const atArg = process.argv[4] ?? process.env.SYNC_AT
const firstMinute = atArg ? Date.parse(atArg) : Math.ceil(serverNow() / 60_000) * 60_000
const instants = Array.from({ length: 5 }, (_, i) => firstMinute + i * 60_000)
const plan = instants.map((t) => {
  const seg = now.segments.find((s) => Date.parse(s.startsAt) <= t && t < Date.parse(s.endsAt))
  return {
    at: new Date(t).toISOString(),
    track: seg ? seg.track.title : null,
    positionMs: seg ? Math.round(seg.offsetAtStartMs + (t - Date.parse(seg.startsAt))) : null,
  }
})

console.log(
  JSON.stringify(
    {
      location,
      measuredAt: new Date(serverNow()).toISOString(),
      bestRoundTripMs: Math.round(clock.rtt),
      clockOffsetMs: Math.round(clock.offset),
      uncertaintyMs: Math.round(clock.rtt / 2),
      programId: now.programId,
      plan,
    },
    null,
    2,
  ),
)
