import { useEffect, useState, useSyncExternalStore } from 'react'
import { Link, useSearchParams } from 'react-router'
import { LogoDisc } from '../../shared/art'
import { formatAmmanTime, formatDuration } from '../../shared/format'
import { SyncPlayer, type PlayerState } from './engine/SyncPlayer'

const BRANCH_KEY = 'ghmaas.branch'

/** The branch player: one tap to start, then it follows the central broadcast on its own all day. */
export function LivePage() {
  const [params] = useSearchParams()
  const branchFromUrl = params.get('branch')
  if (branchFromUrl) localStorage.setItem(BRANCH_KEY, branchFromUrl.toUpperCase())
  const branch = branchFromUrl?.toUpperCase() ?? localStorage.getItem(BRANCH_KEY)

  const [player] = useState(() => new SyncPlayer('main', branch))
  const state = useSyncExternalStore(player.subscribe, player.getState)
  const [details, setDetails] = useState(false)

  useEffect(() => () => void player.stop(), [player])

  return (
    <main className="grain relative grid min-h-dvh place-items-center p-6 text-center sm:p-8">
      <div className="bg-shemagh pointer-events-none absolute inset-x-0 top-0 h-32 opacity-[0.07] [mask-image:linear-gradient(black,transparent)]" aria-hidden />
      <div className="w-full max-w-md space-y-8">
        <header className="space-y-3">
          <Link to="/" className="text-sm tracking-widest text-brass">
            GHMAAS BALADI FM
          </Link>
          <h1 className="font-display text-4xl text-kofiyeh-cream sm:text-5xl">{state.stationName}</h1>
          {branch && <p className="text-sm text-petra-rose">فرع {branch}</p>}
        </header>

        {state.phase === 'idle' ? (
          <button
            type="button"
            onClick={() => void player.start()}
            className="mx-auto grid size-44 place-items-center rounded-full bg-shemagh-red text-2xl font-bold text-kofiyeh-cream shadow-[0_0_60px_-10px] shadow-shemagh-red transition hover:scale-105 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-brass active:scale-95 motion-reduce:transition-none"
          >
            شغّل الراديو
          </button>
        ) : (
          <>
            <Turntable playing={state.phase === 'playing'} />
            <NowPlayingCard state={state} />
          </>
        )}

        {state.phase !== 'idle' && (
          <div className="space-y-3">
            <SyncBadge state={state} />
            <button type="button" onClick={() => setDetails((d) => !d)} className="text-xs text-petra-rose underline underline-offset-4">
              {details ? 'إخفاء تفاصيل المزامنة' : 'تفاصيل المزامنة'}
            </button>
            {details && <SyncDetails state={state} />}
            <div>
              <button type="button" onClick={() => void player.stop()} className="text-xs text-kofiyeh-cream/60 hover:text-kofiyeh-cream">
                إيقاف على هذا الجهاز
              </button>
            </div>
          </div>
        )}
      </div>
    </main>
  )
}

function NowPlayingCard({ state }: { state: PlayerState }) {
  const message: Partial<Record<PlayerState['phase'], string>> = {
    connecting: 'لحظة، عم نحمّي الصاج…',
    closed: 'سكّرنا… بنرجع بكرا الصبح إن شاء الله',
    paused: 'البث موقوف مؤقتاً من الإدارة',
    notStarted: 'البث لسا ما بلّش',
    offline: 'النت فاصل… رح نرجع لحالنا',
  }

  if (!state.segment) {
    return (
      <section aria-live="polite" className="space-y-2 rounded-2xl border border-kofiyeh-cream/10 p-6">
        <p className="text-lg text-kofiyeh-cream">{message[state.phase] ?? 'عم نجهّز البث…'}</p>
        {state.phase === 'closed' && state.nextOpening && (
          <p className="text-sm text-petra-rose">الافتتاح: {formatAmmanTime(state.nextOpening, true)}</p>
        )}
      </section>
    )
  }

  const { track } = state.segment
  const progress = Math.min(100, (state.positionMs / track.durationMs) * 100)
  return (
    <section aria-live="polite" className="space-y-4 rounded-2xl border border-kofiyeh-cream/10 p-6 text-start">
      <p className="text-xs tracking-widest text-brass">{state.phase === 'buffering' ? 'عم نحمّل…' : 'على الهوا الآن'}</p>
      <div>
        <h2 key={track.id} className="animate-sign-flip text-2xl font-bold text-kofiyeh-cream">{track.title}</h2>
        {track.artist && <p className="text-petra-rose">{track.artist}</p>}
      </div>
      <div className="space-y-1">
        <div className="h-1.5 overflow-hidden rounded-full bg-kofiyeh-cream/10" dir="ltr">
          <div className="h-full rounded-full bg-shemagh-red" style={{ width: `${progress}%` }} />
        </div>
        <div className="flex justify-between text-xs text-kofiyeh-cream/60" dir="ltr">
          <span>{formatDuration(state.positionMs)}</span>
          <span>{formatDuration(track.durationMs)}</span>
        </div>
      </div>
      {state.next && <p className="text-sm text-kofiyeh-cream/60">التالي: {state.next.track.title}</p>}
    </section>
  )
}

/** The station disc spins while music plays, inside a shemagh-knot ring that pulses with the beat of the broadcast. */
function Turntable({ playing }: { playing: boolean }) {
  return (
    <div className="relative mx-auto size-48">
      <div
        className={`bg-shemagh absolute inset-0 rounded-full opacity-40 [mask-image:radial-gradient(circle,transparent_58%,black_60%,black_70%,transparent_72%)] ${playing ? 'animate-ring-pulse' : ''}`}
        aria-hidden
      />
      <LogoDisc spinning={playing} className="absolute inset-[18%] drop-shadow-[0_0_30px_rgba(200,16,46,.45)]" />
    </div>
  )
}

function SyncBadge({ state }: { state: PlayerState }) {
  const inSync = state.driftMs !== null && Math.abs(state.driftMs) < 150
  return (
    <p className="inline-flex items-center gap-2 rounded-full border border-kofiyeh-cream/10 px-4 py-1.5 text-sm">
      <span className={`size-2.5 rounded-full ${inSync ? 'bg-flag-green' : 'bg-brass'} motion-safe:animate-pulse`} aria-hidden />
      {inSync ? 'كل الفروع على نفس النغمة' : 'عم نضبط التزامن…'}
    </p>
  )
}

function SyncDetails({ state }: { state: PlayerState }) {
  const rows: [string, string][] = [
    ['الانحراف عن البث', state.driftMs === null ? '—' : `${state.driftMs > 0 ? '+' : ''}${state.driftMs} ms`],
    ['فرق ساعة الجهاز', state.clockOffsetMs === null ? '—' : `${state.clockOffsetMs} ms`],
    ['زمن الذهاب والإياب', state.rttMs === null ? '—' : `${state.rttMs} ms`],
    ['الاتصال المباشر', state.hubConnected ? 'متصل' : 'استطلاع دوري'],
  ]
  return (
    <dl className="mx-auto grid max-w-xs grid-cols-2 gap-x-4 gap-y-1 text-start text-xs text-kofiyeh-cream/70">
      {rows.map(([k, v]) => (
        <div key={k} className="contents">
          <dt>{k}</dt>
          <dd dir="ltr" className="text-end font-mono">
            {v}
          </dd>
        </div>
      ))}
    </dl>
  )
}
