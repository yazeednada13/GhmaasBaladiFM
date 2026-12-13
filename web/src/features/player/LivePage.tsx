import { useEffect, useState, useSyncExternalStore, type CSSProperties } from 'react'
import { Link, useSearchParams } from 'react-router'
import { Landmarks, LogoDisc } from '../../shared/art'
import { formatAmmanTime, formatDuration } from '../../shared/format'
import { VintageRadio, type Lamp } from '../../shared/VintageRadio'
import { SyncPlayer, type PlayerState } from './engine/SyncPlayer'

const BRANCH_KEY = 'ghmaas.branch'

/** Titles may be bilingual ("درب البترا · The Petra Road"): the plate shows each language on its own line. */
const splitTitle = (title: string) => {
  const [first = title, ...rest] = title.split(' · ')
  return { main: first, sub: rest.join(' · ') }
}

const MESSAGES: Partial<Record<PlayerState['phase'], string>> = {
  idle: 'الراديو مطفي',
  connecting: 'لحظة، عم نحمّي الصاج…',
  buffering: 'عم نحمّل الأغنية…',
  closed: 'سكّرنا… بنرجع بكرا الصبح إن شاء الله',
  paused: 'البث موقوف مؤقتاً من الإدارة',
  notStarted: 'البث لسا ما بلّش',
  offline: 'النت فاصل… رح نرجع لحالنا',
}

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

  const idle = state.phase === 'idle'
  const track = state.segment?.track
  const progress = track ? Math.min(1, state.positionMs / track.durationMs) : idle ? 0.06 : 0.5
  const inSync = state.driftMs !== null && Math.abs(state.driftMs) < 150
  const lamp: Lamp = idle ? 'off' : state.phase === 'playing' && inSync ? 'green' : 'amber'
  const lampLabel = idle ? 'مطفي' : lamp === 'green' ? 'متزامن' : 'عم نضبط'
  const title = track ? splitTitle(track.title) : null
  const toggle = () => void (idle ? player.start() : player.stop())

  return (
    <main className="relative flex min-h-dvh flex-col overflow-x-clip bg-coffee text-paper">
      <div className="flag-stripe" aria-hidden />
      <div className="band-sadu" aria-hidden />
      <div className="bg-shemagh pointer-events-none absolute inset-0 top-8 opacity-[0.045]" aria-hidden />
      {/* Warm studio light behind the radio */}
      <div className="pointer-events-none absolute left-1/2 top-24 size-[38rem] -translate-x-1/2 rounded-full bg-[radial-gradient(circle,rgb(200_16_46/0.22),transparent_65%)]" aria-hidden />

      <div className="relative mx-auto flex w-full max-w-xl flex-1 flex-col gap-8 px-5 pb-10 pt-6 sm:pt-8">
        <header className="flex items-center justify-between">
          <Link to="/" className="flex items-center gap-2.5">
            <LogoDisc spinning={state.phase === 'playing'} className="size-11" />
            <span>
              <span className="block font-display text-xl leading-tight">{state.stationName}</span>
              <span className="block text-xs text-paper/55">بث واحد لكل الفروع</span>
            </span>
          </Link>
          {branch && <span className="rounded-full border border-sadu/50 px-3 py-1 text-xs text-sadu">فرع {branch}</span>}
        </header>

        <VintageRadio
          needle={progress}
          marks={track ? [{ at: 0, label: '0:00' }, { at: 1, label: formatDuration(track.durationMs) }] : []}
          plate={title ? title.main : (MESSAGES[state.phase] ?? 'عم نجهّز البث…')}
          plateKey={track?.id ?? state.phase}
          plateSub={title ? (title.sub || (track?.artist ?? 'غماس بلدي FM')) : state.phase === 'closed' && state.nextOpening ? `الافتتاح: ${formatAmmanTime(state.nextOpening, true)}` : 'إذاعة غماس بلدي'}
          lamp={lamp}
          lampLabel={lampLabel}
          playing={state.phase === 'playing'}
          onPower={toggle}
          powerLabel={idle ? 'شغّل الراديو' : 'إيقاف على هذا الجهاز'}
        />

        {idle ? (
          <div className="space-y-4 text-center">
            <button
              type="button"
              onClick={toggle}
              className="rounded-full bg-shemagh-red px-12 py-4 font-display text-2xl text-paper shadow-[0_7px_0_var(--color-radio-red),0_0_50px_-8px_var(--color-shemagh-red)] transition hover:-translate-y-0.5 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-sadu active:translate-y-1 active:shadow-[0_2px_0_var(--color-radio-red)] motion-reduce:transition-none"
            >
              شغّل الراديو
            </button>
            <p className="text-sm text-paper/60">كبسة وحدة الصبح، والراديو بيمشي مع البث لآخر الدوام.</p>
          </div>
        ) : (
          <NowPlaying state={state} />
        )}

        {!idle && (
          <div className="space-y-4 text-center">
            <p className="inline-flex items-center gap-2.5 rounded-full border border-paper/10 bg-coffee-light px-4 py-2 text-sm">
              <span className={`size-2.5 rounded-full ${inSync ? 'bg-flag-green' : 'bg-sadu'} motion-safe:animate-pulse`} aria-hidden />
              {inSync ? 'كل الفروع على نفس النغمة' : 'عم نضبط التزامن…'}
            </p>
            <div className="flex items-center justify-center gap-5 text-xs">
              <button type="button" onClick={() => setDetails((d) => !d)} className="text-sadu underline decoration-sadu/40 underline-offset-4 hover:decoration-sadu">
                {details ? 'إخفاء تفاصيل المزامنة' : 'تفاصيل المزامنة'}
              </button>
              <button type="button" onClick={toggle} className="text-paper/55 hover:text-paper">
                إيقاف على هذا الجهاز
              </button>
            </div>
            {details && <SyncDetails state={state} />}
          </div>
        )}
      </div>

      <div className="relative" style={{ '--lm-main': 'var(--color-coffee-light)', '--lm-accent': '#3a2a1f', '--lm-hole': 'var(--color-coffee)' } as CSSProperties}>
        <Landmarks className="block w-full" />
      </div>
      <div className="flag-stripe" aria-hidden />
    </main>
  )
}

/** Time, a sadu-woven progress strip and what comes next. */
function NowPlaying({ state }: { state: PlayerState }) {
  if (!state.segment) return null
  const { track } = state.segment
  const progress = Math.min(100, (state.positionMs / track.durationMs) * 100)
  return (
    <section className="space-y-4">
      {track.artist && <p className="text-center text-sm text-paper/60">{splitTitle(track.artist).main}</p>}
      <div className="space-y-2">
        <div className="relative h-3 overflow-hidden rounded-full bg-paper/10" dir="ltr">
          <div className="relative h-full overflow-hidden rounded-full bg-shemagh-red transition-[width] duration-200" style={{ width: `${progress}%` }}>
            <div className="band-sadu absolute inset-0 h-full opacity-40 [background-size:22px_12px]" aria-hidden />
          </div>
        </div>
        <div className="flex justify-between text-xs tabular-nums text-paper/60" dir="ltr">
          <span>{formatDuration(state.positionMs)}</span>
          <span>{formatDuration(track.durationMs)}</span>
        </div>
      </div>
      {state.next && (
        <div className="flex items-center gap-3 rounded-2xl border border-dashed border-sadu/40 px-4 py-3">
          <span className="size-2 shrink-0 rotate-45 bg-sadu" aria-hidden />
          <span className="shrink-0 whitespace-nowrap text-sm text-paper/60">الأغنية الجاية</span>
          <span className="truncate font-display text-paper">{state.next.track.title}</span>
        </div>
      )}
    </section>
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
    <dl className="mx-auto grid max-w-xs grid-cols-2 gap-x-4 gap-y-1.5 rounded-2xl bg-coffee-light p-4 text-start text-xs text-paper/75">
      {rows.map(([k, v]) => (
        <div key={k} className="contents">
          <dt>{k}</dt>
          <dd dir="ltr" className="text-end tabular-nums">
            {v}
          </dd>
        </div>
      ))}
    </dl>
  )
}
