/**
 * NTP-style server clock estimate. Device clocks are never trusted: several /time samples are taken and the one
 * with the smallest round trip wins, since its midpoint is the tightest bound on the true offset.
 */
export interface ClockEstimate {
  offsetMs: number
  rttMs: number
}

export type TimeSource = () => Promise<number>

const fetchServerTime: TimeSource = async () => {
  const response = await fetch('/api/v1/time', { cache: 'no-store' })
  if (!response.ok) throw new Error(`time: HTTP ${response.status}`)
  return ((await response.json()) as { serverTimeMs: number }).serverTimeMs
}

/** A monotonic wall clock: immune to the device clock being changed while the page is open. */
export const localNow = (): number => performance.timeOrigin + performance.now()

export async function estimateClock(samples = 6, source: TimeSource = fetchServerTime, now = localNow): Promise<ClockEstimate> {
  let best: ClockEstimate | null = null
  for (let i = 0; i < samples; i++) {
    const sent = now()
    const server = await source()
    const received = now()
    const rttMs = received - sent
    const offsetMs = server - (sent + rttMs / 2)
    if (!best || rttMs < best.rttMs) best = { offsetMs, rttMs }
  }
  if (!best) throw new Error('No clock samples')
  return best
}
