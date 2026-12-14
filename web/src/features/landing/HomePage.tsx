import { useCallback, useEffect, useState, type CSSProperties } from 'react'
import { Link } from 'react-router'
import { api } from '../../shared/api'
import { BrandLogo } from '../../shared/BrandLogo'
import { Landmarks } from '../../shared/art'
import { useBranches } from '../../shared/branches'
import type { NowPlaying } from '../../shared/types'
import { VintageRadio } from '../../shared/VintageRadio'

/** Stops on the tuner: the needle visits the branches before locking onto the station. */
const STOPS = [
  { freq: 89.3, label: 'فرع طبربور' },
  { freq: 93.8, label: 'فرع شارع مكة' },
  { freq: 104.2, label: 'فرع المدينة المنورة' },
  { freq: 99.5, label: 'غماس بلدي FM' },
] as const
const DIAL_MIN = 87.5
const DIAL_MAX = 108
const dialAt = (freq: number) => (freq - DIAL_MIN) / (DIAL_MAX - DIAL_MIN)
const DIAL_MARKS = [
  { at: dialAt(89.3), label: 'طبربور' },
  { at: dialAt(93.8), label: 'مكة' },
  { at: dialAt(99.5), label: 'غماس' },
  { at: dialAt(104.2), label: 'المدينة' },
]

// Guarded: some environments (tests, very old browsers) have no matchMedia.
const prefersReducedMotion = () => typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

/** Adds .is-visible to an element the first time it scrolls into view. */
function useReveal() {
  return useCallback((el: HTMLElement | null) => {
    if (!el) return
    if (prefersReducedMotion() || !('IntersectionObserver' in window)) {
      el.classList.add('is-visible')
      return
    }
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            entry.target.classList.add('is-visible')
            observer.unobserve(entry.target)
          }
        }
      },
      { threshold: 0.3 },
    )
    observer.observe(el)
  }, [])
}

function useNowPlaying() {
  const [now, setNow] = useState<NowPlaying | null>(null)
  useEffect(() => {
    let cancelled = false
    api<NowPlaying>('/api/v1/stations/main/now')
      .then((n) => {
        if (!cancelled) setNow(n)
      })
      .catch(() => undefined)
    return () => {
      cancelled = true
    }
  }, [])
  return now
}

export function HomePage() {
  const reveal = useReveal()
  const branches = useBranches()
  const now = useNowPlaying()
  const onAir = now?.current?.track.title ?? null

  return (
    <main className="overflow-x-clip bg-paper text-ink">
      <Hero />
      <div className="fringe -mt-px bg-paper" aria-hidden />
      <OnAirRibbon title={onAir} />

      {/* The real branches, all on one broadcast */}
      <section className="relative bg-coffee text-paper">
        <div className="bg-shemagh pointer-events-none absolute inset-0 opacity-[0.05]" aria-hidden />
        <div className="relative mx-auto max-w-6xl px-6 py-24 md:py-28">
          <div className="max-w-xl space-y-5">
            <h2 className="font-display text-4xl leading-[1.35] sm:text-5xl">تلات فروع بعمّان، وراديو واحد</h2>
            <p className="text-lg leading-loose text-paper/75">
              بدل ما كل فرع يشغّل على مزاجه، في استوديو واحد بيحدد شو بينسمع. الفروع بتفتح رابط واحد، والسيرفر بحكيلها أي
              أغنية وعند أي ثانية بالزبط.
            </p>
          </div>
          <ul ref={reveal} className="mt-12 grid gap-5 md:grid-cols-3">
            {branches.map((b) => (
              <li key={b.code} className="relative overflow-hidden rounded-3xl border border-paper/10 bg-coffee-light p-6">
                <div className="absolute inset-x-0 top-0 h-1.5 bg-shemagh-red" aria-hidden />
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <p className="text-xs text-sadu">فرع</p>
                    <h3 className="font-display text-3xl">{b.name}</h3>
                  </div>
                  <p className="flex items-center gap-1 rounded-full bg-paper/10 px-3 py-1 text-sm tabular-nums" aria-label={`التقييم ${b.rating} من 5`}>
                    <span className="text-sadu" aria-hidden>
                      ★
                    </span>
                    {b.rating.toFixed(1)}
                  </p>
                </div>
                <dl className="mt-5 space-y-2 text-sm text-paper/80">
                  <div className="flex gap-2">
                    <dt className="text-sadu">العنوان</dt>
                    <dd>{b.address}</dd>
                  </div>
                  <div className="flex gap-2">
                    <dt className="text-sadu">الدوام</dt>
                    <dd>{b.hours}</dd>
                  </div>
                </dl>
                <ul className="mt-5 flex flex-wrap gap-2">
                  {b.highlights.map((h) => (
                    <li key={h} className="rounded-full bg-shemagh-red/20 px-3 py-1 text-xs ring-1 ring-shemagh-red/40">
                      {h}
                    </li>
                  ))}
                </ul>
              </li>
            ))}
          </ul>
        </div>
        <div className="band-sadu" aria-hidden />
      </section>

      {/* Sync: same song, same second */}
      <section className="bg-paper-texture relative">
        <div className="mx-auto grid max-w-6xl items-center gap-14 px-6 py-24 md:grid-cols-2 md:py-32">
          <div className="space-y-6">
            <h2 className="font-display text-4xl leading-[1.35] text-shemagh-red sm:text-5xl">نفس الأغنية، نفس الثانية</h2>
            <p className="max-w-md text-lg leading-loose text-ink/75">
              كل جهاز بيقيس فرق ساعته عن السيرفر وبصحّحه لحاله. إذا تأخر شوي، بسرّع التشغيل بنسبة ما بتنسمع لحد ما يلحق.
              الفرق بين أي فرعين بالعادة أقل من عُشر ثانية.
            </p>
          </div>
          <div className="relative flex items-center justify-center gap-6 sm:gap-10">
            <Phone city="طبربور" tilt={-4} />
            <span className="absolute left-1/2 top-1/2 -translate-x-1/2 -translate-y-1/2 rounded-full bg-flag-green px-3 py-1 text-xs font-bold text-paper shadow-lg" dir="ltr">
              Δ 0.04s
            </span>
            <Phone city="المدينة المنورة" tilt={4} />
          </div>
        </div>
      </section>

      {/* How the broadcast runs: a real sequence */}
      <section id="how" className="bg-paper-texture scroll-mt-8 border-t border-ink/10">
        <div className="mx-auto max-w-6xl px-6 py-24">
          <h2 className="mb-16 text-center font-display text-4xl text-ink sm:text-5xl">من الاستوديو للفرع، بتلات خطوات</h2>
          <ol className="relative grid gap-12 md:grid-cols-3 md:gap-8">
            <span className="absolute inset-x-[16%] top-7 hidden border-t-2 border-dashed border-shemagh-red/40 md:block" aria-hidden />
            {[
              ['الإدارة بتختار', 'المشرف برفع الأغاني، برتّبها بالسحب، وبكبس «انشر». القائمة الجديدة بتبلّش مع الأغنية الجاية، بدون ما تنقطع أغنية.'],
              ['السيرفر بيحسب', 'جدول بث واحد للمحطة كلها: أي أغنية شغالة هلأ، ومن أي ثانية، وشو بعدها، حسب ساعات دوام الفروع.'],
              ['الفروع بتسمع', 'الموظف بفتح الرابط وبكبس «شغّل» مرة وحدة الصبح. الباقي لحاله: الأغاني، التزامن، ورجوع النت إذا فصل.'],
            ].map(([title, body], i) => (
              <li key={title} className="relative space-y-4 text-center">
                <span className="relative mx-auto grid size-14 rotate-45 place-items-center bg-shemagh-red shadow-[0_6px_0_var(--color-radio-red)]">
                  <span className="-rotate-45 font-display text-2xl text-paper">{(i + 1).toLocaleString('ar-JO')}</span>
                </span>
                <h3 className="font-display text-2xl text-ink">{title}</h3>
                <p className="mx-auto max-w-xs leading-relaxed text-ink/70">{body}</p>
              </li>
            ))}
          </ol>
        </div>
      </section>

      {/* Call to action on a red shemagh */}
      <section className="relative overflow-hidden bg-shemagh-red text-paper">
        <div className="bg-shemagh-cream pointer-events-none absolute inset-0 opacity-[0.12]" aria-hidden />
        <div className="relative mx-auto flex max-w-4xl flex-col items-center gap-8 px-6 py-24 text-center">
          <BrandLogo className="size-24 rounded-3xl drop-shadow-[0_8px_16px_rgb(30_22_17/0.4)]" />
          <h2 className="font-display text-4xl leading-snug sm:text-6xl">الصاج حامي والراديو شغّال</h2>
          <Link
            to="/live"
            className="rounded-full bg-paper px-10 py-4 font-display text-2xl text-shemagh-red shadow-[0_8px_0_var(--color-radio-red)] transition hover:-translate-y-0.5 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-paper active:translate-y-1 active:shadow-[0_3px_0_var(--color-radio-red)] motion-reduce:transition-none"
          >
            شغّل الراديو
          </Link>
        </div>
      </section>

      <footer className="bg-paper-texture">
        <div style={{ '--lm-main': 'var(--color-stone)', '--lm-accent': 'var(--color-petra-rose)', '--lm-hole': 'var(--color-paper)' } as CSSProperties}>
          <Landmarks className="block w-full pt-10" />
        </div>
        <div className="space-y-1 border-t border-ink/10 px-6 py-6 text-center text-xs text-ink/60">
          <p>نموذج أولي مُعدّ للتقييم التقني لمجموعة CDR، لمطاعم غماس بلدي</p>
          <p>الموسيقى أصلية ومؤلفة لهذا المشروع، بترخيص CC0</p>
        </div>
        <div className="flag-stripe" aria-hidden />
      </footer>
    </main>
  )
}

function Hero() {
  const [stop, setStop] = useState(() => (prefersReducedMotion() ? STOPS.length - 1 : 0))

  useEffect(() => {
    if (stop >= STOPS.length - 1) return
    const timer = window.setTimeout(() => setStop((s) => s + 1), stop === 0 ? 900 : 560)
    return () => window.clearTimeout(timer)
  }, [stop])

  const current = STOPS[stop] ?? STOPS[0]
  const locked = stop === STOPS.length - 1

  return (
    <section className="bg-paper-texture relative">
      <div className="flag-stripe" aria-hidden />
      <div className="band-sadu" aria-hidden />

      <nav className="mx-auto flex max-w-6xl items-center justify-between px-6 py-5">
        <Link to="/" className="flex items-center gap-2.5">
          <BrandLogo className="size-11 rounded-xl" />
          <span className="font-display text-lg text-ink">غماس بلدي FM</span>
        </Link>
        <Link to="/admin" className="rounded-full border-2 border-ink/15 px-4 py-1.5 text-sm text-ink/80 transition hover:border-shemagh-red hover:text-shemagh-red">
          غرفة التحكم
        </Link>
      </nav>

      <div className="mx-auto grid max-w-6xl items-center gap-12 px-6 pb-20 pt-6 md:grid-cols-[1.05fr_1fr] md:pb-28 md:pt-10">
        <div className="space-y-8 text-center md:text-start">
          <h1 className="font-display leading-[1.15] text-ink">
            <span className="animate-brush-in brush whitespace-nowrap text-[clamp(2.6rem,12vw,3.6rem)] text-paper md:text-[clamp(3rem,6.4vw,5.5rem)]">غماس بلدي</span>
            <span className="mt-2 block text-[clamp(1.6rem,5vw,2.6rem)] text-shemagh-red">راديو الفروع كلها</span>
          </h1>
          <p className="mx-auto max-w-md text-lg leading-loose text-ink/75 md:mx-0">
            نفس الأغنية بنفس الثانية بطبربور وشارع مكة والمدينة المنورة. بث واحد بيوصل كل الفروع، بلمسة زر وحدة.
          </p>
          <div className="flex flex-wrap items-center justify-center gap-4 md:justify-start">
            <Link
              to="/live"
              className="rounded-full bg-shemagh-red px-9 py-3.5 font-display text-xl text-paper shadow-[0_6px_0_var(--color-radio-red)] transition hover:-translate-y-0.5 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-sadu active:translate-y-1 active:shadow-[0_2px_0_var(--color-radio-red)] motion-reduce:transition-none"
            >
              شغّل الراديو
            </Link>
            <a href="#how" className="text-ink/70 underline decoration-sadu decoration-2 underline-offset-8 hover:text-ink">
              كيف بيشتغل؟
            </a>
          </div>
        </div>

        <VintageRadio
          needle={dialAt(current.freq)}
          marks={DIAL_MARKS}
          plate={current.label}
          plateKey={current.label}
          plateSub={<span dir="ltr">{current.freq.toFixed(1)} FM</span>}
          lamp={locked ? 'green' : 'amber'}
          lampLabel={locked ? 'على الهوا' : 'عم ندوّر…'}
          playing={locked}
        />
      </div>
    </section>
  )
}

/** A red ribbon with what is on air right now, running like a shop-front ticker. */
function OnAirRibbon({ title }: { title: string | null }) {
  const line = title ? `على الهوا الآن: ${title}` : 'غماس بلدي FM: بث واحد لكل الفروع'
  const items = Array.from({ length: 6 }, (_, i) => i)
  return (
    <div className="relative overflow-hidden bg-shemagh-red py-3 text-paper" aria-label={line}>
      <div className="flex w-max animate-marquee gap-10 whitespace-nowrap" aria-hidden>
        {[...items, ...items].map((i, k) => (
          <span key={`${i}-${k}`} className="flex items-center gap-10 font-display text-lg">
            {line}
            <span className="size-2 rotate-45 bg-paper/70" />
          </span>
        ))}
      </div>
    </div>
  )
}

/** A stylised phone in a branch: same disc, same playhead as the other one. */
function Phone({ city, tilt }: { city: string; tilt: number }) {
  return (
    <div
      className="w-36 rounded-[2rem] border-[6px] border-ink bg-coffee p-3 text-center shadow-[0_24px_40px_-12px_rgb(30_22_17/0.55)] sm:w-44"
      style={{ transform: `rotate(${tilt}deg)` }}
    >
      <div className="mx-auto mb-3 h-1.5 w-12 rounded-full bg-paper/15" />
      <p className="text-xs text-sadu">فرع {city}</p>
      <BrandLogo className="mx-auto my-3 size-20 rounded-2xl sm:size-24" />
      <p className="truncate font-display text-sm text-paper">على الهوا</p>
      <div dir="ltr" className="mt-2.5 h-1.5 overflow-hidden rounded-full bg-paper/15">
        <div className="h-full rounded-full bg-shemagh-red [animation:shared-playhead_9s_linear_infinite]" />
      </div>
      <div className="mt-3 flex items-center justify-center gap-1.5 text-[11px] text-flag-green">
        <span className="size-1.5 rounded-full bg-flag-green" />
        متزامن
      </div>
    </div>
  )
}
