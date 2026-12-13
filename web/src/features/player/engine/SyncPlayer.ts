import { HubConnectionBuilder, HubConnectionState, LogLevel, type HubConnection } from '@microsoft/signalr'
import type { NowPlaying, Segment, StationStatus } from '../../../shared/types'
import { estimateClock, localNow } from './clock'

/**
 * Plays the central broadcast in sync with every other device.
 *
 * The server publishes a timeline: segments with absolute start times. This engine estimates the server clock,
 * finds the segment that should be playing "now", and keeps the audio element at that exact position:
 * small drift is absorbed by nudging playbackRate, large drift by seeking. A second audio element preloads the
 * next track so the handoff is gapless. The SignalR connection only speeds up reactions to admin changes;
 * playback runs from the prefetched timeline even if the server is unreachable.
 */

export type PlayerPhase = 'idle' | 'connecting' | 'playing' | 'buffering' | 'closed' | 'paused' | 'notStarted' | 'offline'

export interface PlayerState {
  phase: PlayerPhase
  stationName: string
  segment: Segment | null
  next: Segment | null
  positionMs: number
  driftMs: number | null
  clockOffsetMs: number | null
  rttMs: number | null
  nextOpening: string | null
  hubConnected: boolean
}

const TICK_MS = 200
const POLL_MS = 60_000
const CLOCK_RESYNC_MS = 5 * 60_000
const HEARTBEAT_MS = 10_000
const PRELOAD_AHEAD_MS = 20_000
const SEEK_THRESHOLD_MS = 600
const RATE_THRESHOLD_MS = 25
const MAX_RATE_DELTA = 0.03
/** Time between play() and audible output; started slightly ahead so devices land on the same instant. */
const OUTPUT_LATENCY_MS = 60

const segmentKey = (s: Segment) => `${s.programId}:${s.index}:${s.startsAt}`

export class SyncPlayer {
  private readonly listeners = new Set<() => void>()
  private readonly decks: [HTMLAudioElement, HTMLAudioElement]
  private active: 0 | 1 = 0
  private now: NowPlaying | null = null
  private clockOffset = 0
  private timers: number[] = []
  private hub: HubConnection | null = null
  private fetching = false
  private lastFetch = 0
  private lastClockSync = 0
  private state: PlayerState
  private readonly stationSlug: string
  private readonly branchCode: string | null
  private readonly clientId: string
  private wakeLock: WakeLockSentinel | null = null

  constructor(stationSlug: string, branchCode: string | null) {
    this.stationSlug = stationSlug
    this.branchCode = branchCode
    this.clientId = getClientId()
    this.decks = [new Audio(), new Audio()]
    for (const deck of this.decks) {
      deck.preload = 'auto'
      deck.addEventListener('waiting', () => this.tick())
      deck.addEventListener('playing', () => this.tick())
    }
    this.state = {
      phase: 'idle',
      stationName: 'غماس بلدي FM',
      segment: null,
      next: null,
      positionMs: 0,
      driftMs: null,
      clockOffsetMs: null,
      rttMs: null,
      nextOpening: null,
      hubConnected: false,
    }
  }

  subscribe = (listener: () => void) => {
    this.listeners.add(listener)
    return () => this.listeners.delete(listener)
  }

  getState = () => this.state

  /** Must be called from a user gesture (tap): browsers only allow audio that the user started. */
  async start() {
    if (this.state.phase !== 'idle') return
    this.set({ phase: 'connecting' })
    await Promise.all(this.decks.map(unlock))
    await Promise.all([this.syncClock(), this.connectHub()])
    await this.fetchNow()
    this.timers.push(
      window.setInterval(() => this.tick(), TICK_MS),
      window.setInterval(() => void this.sendHeartbeat(), HEARTBEAT_MS),
    )
    document.addEventListener('visibilitychange', this.onVisible)
    void this.requestWakeLock()
    this.tick()
  }

  async stop() {
    this.timers.forEach((t) => window.clearInterval(t))
    this.timers = []
    document.removeEventListener('visibilitychange', this.onVisible)
    this.decks.forEach((d) => {
      d.pause()
      d.removeAttribute('src')
      delete d.dataset.key
    })
    await this.hub?.stop()
    this.hub = null
    await this.wakeLock?.release().catch(() => undefined)
    this.set({ phase: 'idle', segment: null, next: null, driftMs: null })
  }

  private get spare(): 0 | 1 {
    return this.active === 0 ? 1 : 0
  }

  private serverNow = () => localNow() + this.clockOffset

  private onVisible = () => {
    if (document.visibilityState === 'visible') {
      void this.syncClock().then(() => this.fetchNow())
      void this.requestWakeLock()
    }
  }

  private async syncClock() {
    try {
      const estimate = await estimateClock()
      this.clockOffset = estimate.offsetMs
      this.lastClockSync = localNow()
      this.set({ clockOffsetMs: Math.round(estimate.offsetMs), rttMs: Math.round(estimate.rttMs) })
    } catch {
      // Keep the previous estimate; playback continues.
    }
  }

  private async fetchNow() {
    if (this.fetching) return
    this.fetching = true
    try {
      const response = await fetch(`/api/v1/stations/${this.stationSlug}/now`, { cache: 'no-store' })
      if (!response.ok) throw new Error(`HTTP ${response.status}`)
      this.now = (await response.json()) as NowPlaying
      this.lastFetch = localNow()
      this.set({ stationName: this.now.stationName, nextOpening: this.now.nextOpening })
    } catch {
      if (!this.now) this.set({ phase: 'offline' })
    } finally {
      this.fetching = false
    }
  }

  private async connectHub() {
    const hub = new HubConnectionBuilder()
      .withUrl('/hubs/broadcast')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build()
    hub.on('TimelineChanged', () => void this.fetchNow())
    hub.onreconnected(() => {
      this.set({ hubConnected: true })
      void hub.invoke('JoinStation', this.stationSlug)
      void this.fetchNow()
    })
    hub.onreconnecting(() => this.set({ hubConnected: false }))
    hub.onclose(() => this.set({ hubConnected: false }))
    this.hub = hub
    try {
      await hub.start()
      await hub.invoke('JoinStation', this.stationSlug)
      this.set({ hubConnected: true })
    } catch {
      // Polling covers it.
    }
  }

  private tick() {
    if (this.state.phase === 'idle' || !this.now) return
    const sn = this.serverNow()

    const stale = localNow() - this.lastFetch > POLL_MS || sn > Date.parse(this.now.validUntil) - 5 * 60_000
    if (stale) void this.fetchNow()
    if (localNow() - this.lastClockSync > CLOCK_RESYNC_MS) void this.syncClock()

    const segments = this.now.segments
    const index = segments.findIndex((s) => Date.parse(s.startsAt) <= sn && sn < Date.parse(s.endsAt))
    if (index < 0) {
      this.decks.forEach((d) => d.pause())
      const after = segments.find((s) => Date.parse(s.startsAt) > sn) ?? null
      if (after) this.preload(after, sn)
      const phase: PlayerPhase =
        this.now.status === 'onAir' ? (segments.length ? 'buffering' : 'offline') : statusPhase(this.now.status)
      const last = segments.at(-1)
      if (last && sn >= Date.parse(last.endsAt)) void this.fetchNow()
      this.set({ phase: after && phase === 'buffering' ? 'closed' : phase, segment: null, next: after, driftMs: null })
      return
    }

    const segment = segments[index]
    if (!segment) return
    const next = segments[index + 1] ?? null
    const expectedMs = segment.offsetAtStartMs + (sn - Date.parse(segment.startsAt))
    const key = segmentKey(segment)

    let deck = this.decks[this.active]
    if (deck.dataset.key !== key) {
      if (this.decks[this.spare].dataset.key === key) this.active = this.spare
      deck = this.decks[this.active]
      this.decks[this.spare].pause()
      if (deck.dataset.key !== key) {
        load(deck, segment)
      }
      deck.currentTime = (expectedMs + OUTPUT_LATENCY_MS) / 1000
      deck.playbackRate = 1
      void deck.play().catch(() => undefined)
      this.setMediaSession(segment)
    } else if (deck.paused) {
      deck.currentTime = (expectedMs + OUTPUT_LATENCY_MS) / 1000
      void deck.play().catch(() => undefined)
    }

    let driftMs: number | null = null
    const ready = deck.readyState >= HTMLMediaElement.HAVE_FUTURE_DATA && !deck.seeking
    if (ready && !deck.paused) {
      driftMs = deck.currentTime * 1000 - expectedMs
      if (Math.abs(driftMs) > SEEK_THRESHOLD_MS) {
        deck.currentTime = (expectedMs + OUTPUT_LATENCY_MS) / 1000
        deck.playbackRate = 1
      } else if (Math.abs(driftMs) > RATE_THRESHOLD_MS) {
        deck.playbackRate = 1 - Math.max(-MAX_RATE_DELTA, Math.min(MAX_RATE_DELTA, driftMs / 2000))
      } else {
        deck.playbackRate = 1
      }
    }

    if (next && Date.parse(next.startsAt) - sn < PRELOAD_AHEAD_MS) this.preload(next, sn)

    this.set({
      phase: ready ? 'playing' : 'buffering',
      segment,
      next,
      positionMs: expectedMs,
      driftMs: driftMs === null ? null : Math.round(driftMs),
    })
  }

  private preload(segment: Segment, sn: number) {
    const key = segmentKey(segment)
    if (this.decks.some((d) => d.dataset.key === key)) return
    if (Date.parse(segment.startsAt) - sn > PRELOAD_AHEAD_MS) return
    const spare = this.decks[this.spare]
    load(spare, segment)
    spare.currentTime = segment.offsetAtStartMs / 1000
  }

  private async sendHeartbeat() {
    const heartbeat = {
      clientId: this.clientId,
      branchCode: this.branchCode,
      state: this.state.phase,
      trackId: this.state.segment?.track.id ?? null,
      driftMs: this.state.driftMs,
      clockOffsetMs: this.state.clockOffsetMs,
      roundTripMs: this.state.rttMs,
    }
    try {
      if (this.hub?.state === HubConnectionState.Connected) {
        await this.hub.invoke('Heartbeat', heartbeat)
      } else {
        await fetch('/api/v1/heartbeat', {
          method: 'POST',
          headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'ghmaas' },
          body: JSON.stringify(heartbeat),
        })
      }
    } catch {
      // Monitoring is best effort.
    }
  }

  private setMediaSession(segment: Segment) {
    if (!('mediaSession' in navigator)) return
    navigator.mediaSession.metadata = new MediaMetadata({
      title: segment.track.title,
      artist: segment.track.artist ?? 'غماس بلدي FM',
      album: 'غماس بلدي FM',
    })
  }

  private async requestWakeLock() {
    try {
      this.wakeLock = await navigator.wakeLock.request('screen')
    } catch {
      // Not supported or not allowed; kiosk guidance covers it.
    }
  }

  private set(patch: Partial<PlayerState>) {
    const next = { ...this.state, ...patch }
    const changed = (Object.keys(patch) as (keyof PlayerState)[]).some((k) => this.state[k] !== next[k])
    if (!changed) return
    this.state = next
    this.listeners.forEach((l) => l())
  }
}

function statusPhase(status: StationStatus): PlayerPhase {
  return status === 'closed' ? 'closed' : status === 'paused' ? 'paused' : status === 'notStarted' ? 'notStarted' : 'buffering'
}

function load(deck: HTMLAudioElement, segment: Segment) {
  deck.pause()
  deck.src = segment.track.audioUrl
  deck.dataset.key = segmentKey(segment)
  deck.load()
}

/** Plays a few milliseconds of silence inside the user's tap so the element may play later without one (iOS). */
async function unlock(deck: HTMLAudioElement) {
  deck.src = SILENCE
  try {
    await deck.play()
  } catch {
    // Ignored: the real play() reports errors.
  }
  deck.pause()
}

function getClientId(): string {
  const key = 'ghmaas.clientId'
  let id = localStorage.getItem(key)
  if (!id) {
    id = crypto.randomUUID()
    localStorage.setItem(key, id)
  }
  return id
}

const SILENCE = (() => {
  const samples = 800
  const bytes = new Uint8Array(44 + samples * 2)
  const view = new DataView(bytes.buffer)
  const text = (o: number, s: string) => {
    for (let i = 0; i < s.length; i++) view.setUint8(o + i, s.charCodeAt(i))
  }
  text(0, 'RIFF')
  view.setUint32(4, 36 + samples * 2, true)
  text(8, 'WAVEfmt ')
  view.setUint32(16, 16, true)
  view.setUint16(20, 1, true)
  view.setUint16(22, 1, true)
  view.setUint32(24, 8000, true)
  view.setUint32(28, 16000, true)
  view.setUint16(32, 2, true)
  view.setUint16(34, 16, true)
  text(36, 'data')
  view.setUint32(40, samples * 2, true)
  let binary = ''
  bytes.forEach((b) => (binary += String.fromCharCode(b)))
  return `data:audio/wav;base64,${btoa(binary)}`
})()
