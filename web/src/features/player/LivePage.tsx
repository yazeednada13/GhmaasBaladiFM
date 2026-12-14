import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { api } from '../../shared/api'
import { Link, useSearchParams } from 'react-router'
import { BrandLogo } from '../../shared/BrandLogo'
import { branchByCode } from '../../shared/branches'
import { formatAmmanTime, formatDuration } from '../../shared/format'
import { VintageRadio, type Lamp } from '../../shared/VintageRadio'
import { SyncPlayer, type PlayerState } from './engine/SyncPlayer'
import { AmmanNight, Moon, StringLights } from './scene/Backdrop'
import { CanArt, FriesArt, SajArt, SauceArt } from './scene/MenuArt'
import { MenuBoard, Sticker } from './scene/MenuStickers'
import { HeldTray, HeldWrap, Nashmi } from './scene/Nashmi'

const BRANCH_KEY = 'ghmaas.branch'

const MESSAGES: Partial<Record<PlayerState['phase'], string>> = {
  idle: 'الراديو مطفي',
  connecting: 'لحظة، عم نحمّي الصاج…',
  buffering: 'عم نحمّل الأغنية…',
  closed: 'سكّرنا… بنرجع بكرا الصبح إن شاء الله',
  paused: 'البث موقوف مؤقتاً من الإدارة',
  notStarted: 'البث لسا ما بلّش',
  offline: 'النت فاصل… رح نرجع لحالنا',
}

/** What the two nashama say over the counter, in turn, while the music plays. */
const SAYINGS = [
  'يا هلا بالنشامى!',
  'صحتين وعافية',
  'الصاج حامي يا جماعة',
  'غمّس وتوكّل',
  'على راسي، طلبك جاهز',
  'زيدها شطّة يا معلّم!',
  'نفس الأغنية بكل الفروع',
  'من طبربور لشارع مكة، سمّعنا',
  'هيك الأكل البلدي ولا بلاش',
  'الله يعطيكم العافية',
]


/** Titles may be bilingual ("درب البترا · The Petra Road"): Arabic first, English second. */
const splitTitle = (title: string) => {
  const [first = title, ...rest] = title.split(' · ')
  return { main: first, sub: rest.join(' · ') }
}

function useAmmanClock() {
  const [now, setNow] = useState(() => new Date())
  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), 30_000)
    return () => window.clearInterval(id)
  }, [])
  return new Intl.DateTimeFormat('ar-JO', { timeZone: 'Asia/Amman', hour: 'numeric', minute: '2-digit' }).format(now)
}

function useSaying(active: boolean) {
  const [index, setIndex] = useState(0)
  useEffect(() => {
    if (!active) return
    const id = window.setInterval(() => setIndex((i) => (i + 1) % SAYINGS.length), 3800)
    return () => window.clearInterval(id)
  }, [active])
  return index
}

interface DaypartTrack {
  id: string
  title: string
  artist: string | null
  durationMs: number
  audioUrl: string
}

interface Daypart {
  tracks: DaypartTrack[]
  name: string
  description: string
  start: string
  end: string
  isCurrent: boolean
}

interface Programming {
  enabled: boolean
  currentIndex: number
  slots: Daypart[]
}

/** The day's dayparts (Fairuz in the morning … rayeq at night), refreshed every minute. */
function useProgramming() {
  const [programming, setProgramming] = useState<Programming | null>(null)
  useEffect(() => {
    let alive = true
    const load = () =>
      void api<Programming>('/api/v1/stations/main/programming')
        .then((p) => alive && setProgramming(p))
        .catch(() => undefined)
    load()
    const id = window.setInterval(load, 60_000)
    return () => {
      alive = false
      window.clearInterval(id)
    }
  }, [])
  return programming
}

interface Preview {
  slot: number
  track: number
}

/**
 * Plays a daypart's songs from the start, on this device only, so anyone can hear what each daypart sounds like
 * before its time comes. It is not the broadcast: the live radio stops while a preview plays.
 */
function useDaypartPreview(slots: Daypart[] | undefined) {
  const audio = useRef<HTMLAudioElement | null>(null)
  const [preview, setPreview] = useState<Preview | null>(null)

  useEffect(() => () => audio.current?.pause(), [])

  useEffect(() => {
    const el = audio.current
    if (!el) return
    if (!preview) {
      el.pause()
      return
    }
    const track = slots?.[preview.slot]?.tracks[preview.track]
    if (!track) return
    el.src = track.audioUrl
    void el.play().catch(() => setPreview(null))
  }, [preview, slots])

  const play = (slot: number) => {
    audio.current ??= new Audio()
    audio.current.onended = () =>
      setPreview((p) => {
        const count = p ? (slots?.[p.slot]?.tracks.length ?? 0) : 0
        return p && count > 0 ? { slot: p.slot, track: (p.track + 1) % count } : null
      })
    setPreview({ slot, track: 0 })
  }
  const next = () =>
    setPreview((p) => {
      const count = p ? (slots?.[p.slot]?.tracks.length ?? 0) : 0
      return p && count > 0 ? { slot: p.slot, track: (p.track + 1) % count } : p
    })
  const stop = () => setPreview(null)
  return { preview, play, next, stop }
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
  const clock = useAmmanClock()
  const programming = useProgramming()
  const daypart = programming?.slots[programming.currentIndex]
  const preview = useDaypartPreview(programming?.slots)

  useEffect(() => () => void player.stop(), [player])

  const idle = state.phase === 'idle'
  const playing = state.phase === 'playing'
  const saying = useSaying(playing)
  const track = state.segment?.track
  const title = track ? splitTitle(track.title) : null
  const progress = track ? Math.min(1, state.positionMs / track.durationMs) : idle ? 0.06 : 0.5
  const inSync = state.driftMs !== null && Math.abs(state.driftMs) < 150
  const lamp: Lamp = idle ? 'off' : playing && inSync ? 'green' : 'amber'
  const lampLabel = idle ? 'مطفي' : lamp === 'green' ? 'متزامن' : 'عم نضبط'
  const toggle = () => {
    if (idle) preview.stop()
    void (idle ? player.start() : player.stop())
  }
  const listenTo = (slot: number) => {
    if (!idle) void player.stop()
    preview.play(slot)
  }

  return (
    <main className="relative flex min-h-dvh flex-col overflow-x-clip bg-coffee text-paper">
      <div className="flag-stripe" aria-hidden />

      {/* Header */}
      <header className="relative z-20 border-b border-paper/10 bg-coffee/90 backdrop-blur">
        <div className="mx-auto flex max-w-7xl items-center justify-between gap-4 px-4 py-3 sm:px-6">
          <Link to="/" className="flex items-center gap-3">
            <BrandLogo className="size-12 rounded-2xl shadow-[0_4px_14px_rgb(200_16_46/0.35)] sm:size-14" />
            <span>
              <span className="block font-display text-xl leading-tight sm:text-2xl">{state.stationName}</span>
              <span className="block text-xs text-sadu">مطاعم غماس بلدي، صواني وكباب</span>
            </span>
          </Link>
          <div className="flex items-center gap-2 text-xs sm:gap-3">
            <span className="hidden items-center gap-1.5 rounded-full bg-coffee-light px-3 py-1.5 text-paper/75 sm:flex">
              <span className="size-1.5 rounded-full bg-sadu" aria-hidden />
              الساعة بعمّان {clock}
            </span>
            {branch && <span className="rounded-full border border-sadu/50 px-3 py-1.5 text-sadu">فرع {branchByCode(branch)?.name ?? branch}</span>}
          </div>
        </div>
      </header>

      {/* The stage: night over Amman, the counter, the nashama and the radio */}
      <section className="stage relative isolate overflow-hidden" data-playing={playing ? 'true' : undefined}>
        <div className="absolute inset-0 -z-10 bg-[radial-gradient(ellipse_at_50%_35%,#5a1a1d_0%,#2b1712_45%,var(--color-coffee)_80%)]" aria-hidden />
        <div className="bg-shemagh-cream absolute inset-0 -z-10 opacity-[0.03]" aria-hidden />
        <Moon className="absolute left-[6%] top-14 -z-10 w-24 sm:w-32" />
        <StringLights className="absolute inset-x-0 top-0 -z-10 h-14 w-full sm:h-20" />
        <AmmanNight className="absolute inset-x-0 bottom-16 -z-10 h-56 w-full sm:h-72" />

        <div className="mx-auto grid max-w-7xl grid-cols-1 items-end px-4 pt-16 sm:px-6 lg:grid-cols-[1fr_minmax(0,30rem)_1fr] lg:gap-6 lg:pt-20">
          {/* Right side in RTL: the nashmi with the wrap, floating wrap and kebab */}
          <div className="relative hidden h-full min-h-[22rem] lg:block">
            <Sticker file="kofta-tomato" size="sm" tilt={5} className="animate-float absolute left-[4%] top-6 [animation-delay:-2s]" />
            <Bubble text={SAYINGS[saying] ?? ''} show={playing && saying % 2 === 0} side="right" />
            <Nashmi look="beard" holding={<HeldWrap />} className="absolute bottom-0 right-[12%] w-40 xl:w-44" />
          </div>

          <div className="relative z-10 pb-36 sm:pb-40 lg:pb-2">
            <VintageRadio
              needle={progress}
              marks={track ? [{ at: 0, label: '0:00' }, { at: 1, label: formatDuration(track.durationMs) }] : []}
              plate={title ? title.main : (MESSAGES[state.phase] ?? 'عم نجهّز البث…')}
              plateKey={track?.id ?? state.phase}
              plateSub={title ? title.sub || (track?.artist ?? 'غماس بلدي FM') : state.phase === 'closed' && state.nextOpening ? `الافتتاح: ${formatAmmanTime(state.nextOpening, true)}` : 'إذاعة غماس بلدي'}
              lamp={lamp}
              lampLabel={lampLabel}
              playing={playing}
              onPower={toggle}
              powerLabel={idle ? 'شغّل الراديو' : 'إيقاف على هذا الجهاز'}
            />
          </div>

          {/* Left side in RTL: the nashmi with the tray, the saj and fries */}
          <div className="relative hidden h-full min-h-[22rem] lg:block">
            <Sticker file="mixed-grill" size="sm" tilt={-5} className="animate-float absolute right-[4%] top-6 [animation-delay:-1s]" />
            <Bubble text={SAYINGS[saying] ?? ''} show={playing && saying % 2 === 1} side="left" />
            <Nashmi look="moustache" holding={<HeldTray />} offset={0.15} className="absolute bottom-0 left-[10%] w-40 xl:w-44" />
            <SajArt className="absolute -bottom-1 right-[2%] w-36" />
          </div>
        </div>

        {/* The counter, with a sadu runner, the food on top and the characters behind it */}
        <div className="relative z-10">
          <div className="pointer-events-none absolute inset-x-0 bottom-full -mb-1 mx-auto flex max-w-7xl items-end justify-between px-6 lg:px-24" aria-hidden>
            <span className="flex items-end gap-2">
              <CanArt className="on-beat w-6 sm:w-8" />
              <SauceArt className="on-beat w-10 [animation-delay:.15s] sm:w-12" />
            </span>
            <span className="flex items-end gap-1 lg:hidden">
              <Nashmi look="beard" holding={<HeldWrap />} className="-mb-1 w-20 sm:w-24" />
              <Nashmi look="moustache" holding={<HeldTray />} offset={0.15} className="-mb-1 w-20 sm:w-24" />
            </span>
            <FriesArt className="on-beat w-10 [animation-delay:.3s] sm:w-12 lg:hidden" />
          </div>
          <div className="band-sadu" aria-hidden />
          <div className="relative bg-[linear-gradient(#6b4a2f,#4a3020)] shadow-[0_-6px_20px_rgb(0_0_0/0.35)]">
            <div className="absolute inset-0 bg-[repeating-linear-gradient(90deg,transparent_0_120px,rgb(0_0_0/0.12)_120px_122px)]" aria-hidden />
            <div className="relative mx-auto flex max-w-7xl flex-col items-center gap-4 px-4 py-5 text-center sm:flex-row sm:justify-between sm:px-6 sm:text-start">
              <div>
                <p className="font-display text-xl text-paper">
                  {idle ? 'كبسة وحدة الصبح، والراديو بيمشي لحاله' : playing ? 'الراديو شغّال، والكل على نفس النغمة' : (MESSAGES[state.phase] ?? '')}
                </p>
                {daypart && (
                  <p className="mt-1 text-sm text-paper/70">
                    الفقرة هلأ: <span className="font-display text-sadu">{daypart.name}</span>
                  </p>
                )}
              </div>
              <PowerButton on={!idle} onClick={toggle} />
            </div>
          </div>
        </div>
      </section>

      {programming && programming.slots.length > 0 && (
        <DayProgram slots={programming.slots} preview={preview.preview} onListen={listenTo} onNext={preview.next} onStop={preview.stop} />
      )}

      {/* Details under the counter */}
      <section className="relative flex-1 bg-coffee">
        <div className="bg-shemagh absolute inset-0 opacity-[0.035]" aria-hidden />
        <div className="relative mx-auto grid max-w-7xl gap-5 px-4 py-8 sm:px-6 md:grid-cols-[1.4fr_1fr_1fr]">
          <NowPlayingCard state={state} title={title} />

          <article className="space-y-4 rounded-3xl border border-paper/10 bg-coffee-light p-5">
            {state.next ? (
              <div>
                <h3 className="text-sm text-sadu">الأغنية الجاية</h3>
                <p className="mt-1 truncate font-display text-xl">{splitTitle(state.next.track.title).main}</p>
                <p className="truncate text-xs text-paper/55">{splitTitle(state.next.track.title).sub}</p>
              </div>
            ) : (
              <div>
                <h3 className="text-sm text-sadu">الأغنية الجاية</h3>
                <p className="mt-1 text-paper/55">بتطلع هون أول ما يشتغل الراديو</p>
              </div>
            )}
          </article>

          <article className="space-y-4 rounded-3xl border border-paper/10 bg-coffee-light p-5">
            <h3 className="text-sm text-sadu">التزامن مع الفروع</h3>
            <p className="flex items-center gap-2.5 text-lg">
              <span className={`size-3 rounded-full ${idle ? 'bg-paper/25' : inSync ? 'bg-flag-green' : 'bg-sadu'} ${idle ? '' : 'motion-safe:animate-pulse'}`} aria-hidden />
              {idle ? 'شغّل الراديو لتنضم للبث' : inSync ? 'كل الفروع على نفس النغمة' : 'عم نضبط التزامن…'}
            </p>
            {!idle && (
              <div className="flex flex-wrap items-center gap-4 text-xs">
                <button type="button" onClick={() => setDetails((d) => !d)} className="text-sadu underline decoration-sadu/40 underline-offset-4 hover:decoration-sadu">
                  {details ? 'إخفاء تفاصيل المزامنة' : 'تفاصيل المزامنة'}
                </button>
              </div>
            )}
            {details && !idle && <SyncDetails state={state} />}
          </article>
        </div>
      </section>

      <MenuBoard />

      {/* Sayings ribbon */}
      <div className="relative overflow-hidden bg-shemagh-red py-2.5" aria-hidden>
        <div className="bg-shemagh-cream absolute inset-0 opacity-[0.1]" />
        <div className="relative flex w-max animate-marquee gap-8 whitespace-nowrap">
          {[...SAYINGS, ...SAYINGS].map((s, i) => (
            <span key={`${s}-${i}`} className="flex items-center gap-8 font-display text-base text-paper">
              {s}
              <span className="size-1.5 rotate-45 bg-paper/70" />
            </span>
          ))}
        </div>
      </div>
      <div className="flag-stripe" aria-hidden />
    </main>
  )
}

/** The one big switch: red "شغّل الراديو" when off, a cream "إيقاف الراديو" with a stop square when on. */
function PowerButton({ on, onClick }: { on: boolean; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={on}
      className={`group flex min-w-[15rem] items-center justify-center gap-3 rounded-full px-8 py-3.5 font-display text-2xl transition hover:-translate-y-0.5 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-sadu active:translate-y-1 motion-reduce:transition-none ${
        on
          ? 'bg-paper text-radio-red shadow-[0_6px_0_#c9b796] active:shadow-[0_2px_0_#c9b796]'
          : 'bg-shemagh-red text-paper shadow-[0_6px_0_var(--color-radio-red),0_0_40px_-6px_var(--color-shemagh-red)] active:shadow-[0_2px_0_var(--color-radio-red)]'
      }`}
    >
      <span className={`grid size-9 place-items-center rounded-full ${on ? 'bg-shemagh-red' : 'bg-paper'}`} aria-hidden>
        {on ? <span className="size-3 rounded-[3px] bg-paper" /> : <span className="ms-0.5 size-0 border-y-[7px] border-s-[11px] border-y-transparent border-s-shemagh-red" />}
      </span>
      {on ? 'إيقاف الراديو' : 'شغّل الراديو'}
    </button>
  )
}

/** Today's dayparts as a strip of radio-program cards, with the one on air lit up. */
interface DayProgramProps {
  slots: Daypart[]
  preview: Preview | null
  onListen: (slot: number) => void
  onNext: () => void
  onStop: () => void
}

function DayProgram({ slots, preview, onListen, onNext, onStop }: DayProgramProps) {
  const previewing = preview ? slots[preview.slot] : undefined
  const previewTrack = preview ? previewing?.tracks[preview.track] : undefined
  return (
    <section className="relative bg-coffee-light" aria-labelledby="day-program">
      <div className="bg-shemagh-cream absolute inset-0 opacity-[0.03]" aria-hidden />
      <div className="relative mx-auto max-w-7xl px-4 py-6 sm:px-6">
        <h2 id="day-program" className="font-display text-2xl text-paper">
          برنامج اليوم
        </h2>
        <p className="text-sm text-paper/60">نفس البرنامج بكل الفروع، وبيتبدّل لحاله مع آخر أغنية بكل فقرة. بدك تعرف شو بكل فقرة؟ اسمعها من هون.</p>
        {previewing && previewTrack && (
          <div className="mt-4 flex flex-wrap items-center gap-3 rounded-2xl border border-sadu/40 bg-coffee px-4 py-3" role="status">
            <span className="flex size-8 items-center justify-center rounded-full bg-sadu text-coffee" aria-hidden>
              ♪
            </span>
            <p className="min-w-0 flex-1 text-sm">
              <span className="text-sadu">معاينة فقرة {previewing.name}</span>
              <span className="mx-2 text-paper/40">|</span>
              <span className="font-display text-base">{previewTrack.title.split(' · ')[0]}</span>
              <span className="ms-2 text-xs text-paper/50">
                ({preview ? preview.track + 1 : 0} من {previewing.tracks.length})
              </span>
            </p>
            <p className="w-full text-xs text-paper/50 sm:w-auto">هاي معاينة على جهازك بس، مش البث المباشر</p>
            <div className="flex gap-2">
              <button type="button" onClick={onNext} className="rounded-full border border-paper/20 px-4 py-1.5 text-sm hover:border-paper/50">
                الأغنية اللي بعدها
              </button>
              <button type="button" onClick={onStop} className="rounded-full bg-paper px-4 py-1.5 text-sm text-radio-red">
                وقّف المعاينة
              </button>
            </div>
          </div>
        )}
        <ol className="mt-4 grid grid-flow-col auto-cols-[minmax(11rem,1fr)] gap-3 overflow-x-auto pb-2">
          {slots.map((slot, index) => (
            <li
              key={slot.name}
              aria-current={slot.isCurrent ? 'true' : undefined}
              className={`relative overflow-hidden rounded-2xl p-4 ${slot.isCurrent ? 'bg-shemagh-red text-paper shadow-[0_5px_0_var(--color-radio-red)]' : 'border border-paper/10 bg-coffee text-paper/80'}`}
            >
              {slot.isCurrent && <div className="bg-shemagh-cream absolute inset-0 opacity-[0.08]" aria-hidden />}
              <div className="relative">
                <p className="flex items-center justify-between gap-2 text-xs tabular-nums" dir="ltr">
                  <span>
                    {slot.start} – {slot.end}
                  </span>
                  {slot.isCurrent && (
                    <span className="flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-full bg-paper/20 px-2 py-0.5" dir="rtl">
                      <span className="size-1.5 rounded-full bg-paper motion-safe:animate-pulse" aria-hidden />
                      على الهوا
                    </span>
                  )}
                </p>
                <p className={`mt-2 font-display text-xl ${slot.isCurrent ? '' : 'text-paper'}`}>{slot.name}</p>
                <p className={`mt-1 text-xs ${slot.isCurrent ? 'text-paper/85' : 'text-paper/55'}`}>{slot.description}</p>
                <button
                  type="button"
                  onClick={() => onListen(index)}
                  disabled={slot.tracks.length === 0}
                  aria-pressed={preview?.slot === index}
                  className={`mt-3 flex items-center gap-2 rounded-full px-3 py-1.5 text-xs transition disabled:opacity-40 ${
                    slot.isCurrent ? 'bg-paper text-radio-red' : 'border border-paper/20 text-paper hover:border-sadu hover:text-sadu'
                  }`}
                >
                  <span aria-hidden>{preview?.slot === index ? '♪' : '▶'}</span>
                  {preview?.slot === index ? 'عم تسمعها' : `اسمع الفقرة (${slot.tracks.length} أغاني)`}
                </button>
              </div>
            </li>
          ))}
        </ol>
      </div>
    </section>
  )
}

function Bubble({ text, show, side }: { text: string; show: boolean; side: 'left' | 'right' }) {
  if (!show) return null
  return (
    <p
      key={text}
      className={`animate-bubble absolute top-28 z-10 max-w-[12rem] rounded-2xl bg-paper px-4 py-2 font-display text-base text-ink shadow-[0_8px_20px_rgb(0_0_0/0.35)] ${side === 'right' ? 'right-[40%]' : 'left-[38%]'}`}
    >
      {text}
      <span className={`absolute -bottom-2 size-4 rotate-45 bg-paper ${side === 'right' ? 'right-6' : 'left-6'}`} aria-hidden />
    </p>
  )
}

function NowPlayingCard({ state, title }: { state: PlayerState; title: { main: string; sub: string } | null }) {
  const track = state.segment?.track
  const progress = track ? Math.min(100, (state.positionMs / track.durationMs) * 100) : 0
  return (
    <article className="relative overflow-hidden rounded-3xl bg-shemagh-red p-5 text-paper shadow-[0_6px_0_var(--color-radio-red)]">
      <div className="bg-shemagh-cream absolute inset-0 opacity-[0.08]" aria-hidden />
      <div className="relative space-y-4">
        <h3 className="flex items-center gap-2 text-sm text-paper/85">
          <span className={`size-2 rounded-full ${state.phase === 'playing' ? 'bg-paper motion-safe:animate-pulse' : 'bg-paper/40'}`} aria-hidden />
          على الهوا الآن
        </h3>
        {title && track ? (
          <>
            <div>
              <p key={track.id} className="animate-sign-flip font-display text-3xl leading-snug">
                {title.main}
              </p>
              <p className="text-sm text-paper/75">
                {title.sub}
                {track.artist ? ` — ${splitTitle(track.artist).main}` : ''}
              </p>
            </div>
            <div className="space-y-1.5">
              <div className="relative h-3 overflow-hidden rounded-full bg-coffee/40" dir="ltr">
                <div className="relative h-full overflow-hidden rounded-full bg-paper transition-[width] duration-200" style={{ width: `${progress}%` }}>
                  <div className="band-sadu absolute inset-0 h-full opacity-60 [background-size:22px_12px]" aria-hidden />
                </div>
              </div>
              <div className="flex justify-between text-xs tabular-nums text-paper/75" dir="ltr">
                <span>{formatDuration(state.positionMs)}</span>
                <span>{formatDuration(track.durationMs)}</span>
              </div>
            </div>
          </>
        ) : (
          <p className="font-display text-2xl">{MESSAGES[state.phase] ?? 'عم نجهّز البث…'}</p>
        )}
      </div>
    </article>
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
    <dl className="grid grid-cols-2 gap-x-4 gap-y-1.5 rounded-2xl bg-coffee p-4 text-xs text-paper/75">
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
