import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../shared/api'
import { JordanMap, Landmarks, LogoDisc } from '../../shared/art'
import type { NowPlaying } from '../../shared/types'

/** Stops on the tuner: the needle visits Jordanian cities before locking onto the station. */
const STOPS = [
  { freq: 88.4, label: 'عمّان' },
  { freq: 90.2, label: 'إربد' },
  { freq: 92.6, label: 'الزرقاء' },
  { freq: 94.1, label: 'جرش' },
  { freq: 96.3, label: 'البترا' },
  { freq: 101.7, label: 'العقبة' },
  { freq: 98.6, label: 'غماس بلدي FM' },
] as const
const DIAL_MIN = 87.5
const DIAL_MAX = 108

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
      { threshold: 0.25 },
    )
    observer.observe(el)
  }, [])
}

export function HomePage() {
  const reveal = useReveal()
  return (
    <main className="grain overflow-x-clip">
      <Hero />
      <div className="fringe" aria-hidden />
      <OnAirStrip />

      <section className="mx-auto grid max-w-5xl items-center gap-10 px-6 py-24 md:grid-cols-2">
        <div ref={reveal} className="reveal space-y-5">
          <p className="text-sm tracking-widest text-brass">الفكرة</p>
          <h2 className="font-display text-4xl leading-snug text-kofiyeh-cream">فرع واحد… ولا عشرين؟</h2>
          <p className="text-lg leading-loose text-kofiyeh-cream/75">
            بدل ما كل فرع يشغّل قائمته على مزاجه، في استوديو واحد بعمّان بيحدد شو بينسمع. كل فرع بيفتح رابط واحد،
            والسيرفر بحكيله أي أغنية وعند أي ثانية بالزبط.
          </p>
        </div>
        <div ref={reveal} className="reveal">
          <JordanMap className="mx-auto w-full max-w-sm" />
        </div>
      </section>

      <div className="band-sadu opacity-70" aria-hidden />

      <section className="bg-shemagh-red/5 relative">
        <div className="bg-shemagh pointer-events-none absolute inset-0 opacity-[0.06]" aria-hidden />
        <div className="relative mx-auto grid max-w-5xl items-center gap-12 px-6 py-24 md:grid-cols-2">
          <div ref={reveal} className="reveal flex justify-center gap-5">
            <Phone city="إربد" />
            <Phone city="العقبة" />
          </div>
          <div ref={reveal} className="reveal space-y-5">
            <p className="text-sm tracking-widest text-brass">التزامن</p>
            <h2 className="font-display text-4xl leading-snug text-kofiyeh-cream">نفس الأغنية، نفس الثانية</h2>
            <p className="text-lg leading-loose text-kofiyeh-cream/75">
              كل جهاز بيقيس فرق ساعته عن السيرفر وبيصحّحه لحاله، وإذا تأخر شوي بسرّع التشغيل بنسبة صغيرة ما بتنسمع لحد
              ما يلحق. الفرق بين جهازين بالعادة أقل من عُشر ثانية.
            </p>
          </div>
        </div>
      </section>

      <section className="mx-auto max-w-5xl px-6 py-24">
        <h2 ref={reveal} className="reveal mb-12 text-center font-display text-4xl text-kofiyeh-cream">
          كيف بيمشي البث؟
        </h2>
        <ol className="grid gap-6 md:grid-cols-3">
          {[
            ['الإدارة بتختار', 'المشرف برفع الأغاني، برتّبها، وبكبس «انشر على الهوا». التغيير بيبلّش مع الأغنية الجاية.'],
            ['السيرفر بيحسب', 'جدول بث واحد للمحطة كلها: أي أغنية شغالة هلأ، ومن أي ثانية، وشو بعدها.'],
            ['الفروع بتسمع', 'كل فرع بيفتح الرابط وبكبس «شغّل» مرة وحدة، والباقي أوتوماتيك لآخر الدوام.'],
          ].map(([title, body], i) => (
            <li
              key={title}
              ref={reveal}
              className="reveal space-y-3 rounded-2xl border border-kofiyeh-cream/10 p-6"
              style={{ transitionDelay: `${i * 120}ms` }}
            >
              <span className="font-display text-3xl text-shemagh-red">{(i + 1).toLocaleString('ar-JO')}</span>
              <h3 className="text-xl font-bold text-kofiyeh-cream">{title}</h3>
              <p className="leading-relaxed text-kofiyeh-cream/70">{body}</p>
            </li>
          ))}
        </ol>
      </section>

      <section className="px-6 pb-24 text-center">
        <Link
          to="/live"
          className="inline-block rounded-full bg-shemagh-red px-10 py-4 font-display text-2xl text-kofiyeh-cream shadow-[0_0_60px_-10px] shadow-shemagh-red transition hover:scale-105 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-brass motion-reduce:transition-none"
        >
          شغّل الراديو
        </Link>
      </section>

      <Landmarks className="block w-full text-kofiyeh-cream" />
      <footer className="space-y-1 border-t border-kofiyeh-cream/10 px-6 py-6 text-center text-xs text-kofiyeh-cream/50">
        <p>نموذج أولي مُعدّ للتقييم التقني لمجموعة CDR · مطاعم غماس بلدي</p>
        <p>الموسيقى أصلية ومؤلفة لهذا المشروع (CC0)</p>
      </footer>
    </main>
  )
}

function Hero() {
  const [stop, setStop] = useState(() => (prefersReducedMotion() ? STOPS.length - 1 : 0))

  useEffect(() => {
    if (stop >= STOPS.length - 1) return
    const timer = window.setTimeout(() => setStop((s) => s + 1), stop === 0 ? 700 : 520)
    return () => window.clearTimeout(timer)
  }, [stop])

  const current = STOPS[stop] ?? STOPS[0]
  const locked = stop === STOPS.length - 1
  const needle = ((current.freq - DIAL_MIN) / (DIAL_MAX - DIAL_MIN)) * 100

  return (
    <section className="relative flex min-h-dvh flex-col items-center justify-center gap-10 px-6 pt-16 text-center">
      <div className="bg-shemagh pointer-events-none absolute inset-x-0 top-0 h-40 opacity-[0.07] [mask-image:linear-gradient(black,transparent)]" aria-hidden />

      <LogoDisc spinning className="size-28 drop-shadow-[0_0_30px_rgba(200,16,46,.45)]" />

      <div className="space-y-4">
        <p className="text-sm tracking-[0.3em] text-brass">GHMAAS BALADI FM</p>
        <h1 className="font-display text-5xl text-kofiyeh-cream sm:text-7xl">
          <span className="brush">غماس بلدي FM</span>
        </h1>
        <p className="mx-auto max-w-xl text-lg leading-relaxed text-kofiyeh-cream/80">
          راديو واحد لكل الفروع: نفس الأغنية، بنفس الثانية، من إربد للعقبة.
        </p>
      </div>

      {/* The tuner */}
      <div className="w-full max-w-lg space-y-3" aria-live="polite">
        <div className="flex items-baseline justify-center gap-3">
          <span key={current.label} className={`animate-sign-flip font-display text-2xl ${locked ? 'text-shemagh-red' : 'text-kofiyeh-cream/70'}`}>
            {current.label}
          </span>
          <span dir="ltr" className="font-mono text-sm text-brass">
            {current.freq.toFixed(1)} FM
          </span>
        </div>
        <div dir="ltr" className="relative h-12 rounded-lg border border-kofiyeh-cream/15 bg-kofiyeh-cream/[0.03]">
          <div className="absolute inset-x-3 bottom-2 flex h-5 items-end justify-between" aria-hidden>
            {Array.from({ length: 41 }, (_, i) => (
              <span key={i} className={`w-px bg-kofiyeh-cream/40 ${i % 5 === 0 ? 'h-5' : 'h-2.5'}`} />
            ))}
          </div>
          <span
            className="absolute inset-y-1 w-0.5 rounded bg-shemagh-red shadow-[0_0_12px] shadow-shemagh-red transition-[left] duration-500 ease-out-soft motion-reduce:transition-none"
            style={{ left: `calc(12px + (100% - 24px) * ${needle / 100})` }}
            aria-hidden
          />
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-center gap-4">
        <Link
          to="/live"
          className="rounded-full bg-shemagh-red px-8 py-3 font-display text-xl text-kofiyeh-cream transition hover:scale-105 focus-visible:outline-4 focus-visible:outline-offset-4 focus-visible:outline-brass motion-reduce:transition-none"
        >
          شغّل الراديو
        </Link>
        <Link to="/admin" className="rounded-full border border-kofiyeh-cream/25 px-6 py-3 text-kofiyeh-cream/80 hover:border-kofiyeh-cream/60 hover:text-kofiyeh-cream">
          غرفة التحكم
        </Link>
      </div>
    </section>
  )
}

/** One line with what is on air right now, straight from the broadcast API. */
function OnAirStrip() {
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

  const title = now?.current?.track.title
  if (!title) return null
  return (
    <p className="flex items-center justify-center gap-3 bg-thobe-black px-6 py-4 text-center text-kofiyeh-cream/85">
      <span className="size-2.5 rounded-full bg-flag-green motion-safe:animate-pulse" aria-hidden />
      على الهوا الآن: <strong className="font-bold text-kofiyeh-cream">{title}</strong>
    </p>
  )
}

/** A stylised phone showing the shared playhead; both phones run the same animation, i.e. stay in step. */
function Phone({ city }: { city: string }) {
  return (
    <div className="w-36 rounded-[1.8rem] border-4 border-kofiyeh-cream/20 bg-thobe-black p-3 shadow-2xl sm:w-40">
      <div className="mx-auto mb-3 h-1.5 w-10 rounded-full bg-kofiyeh-cream/20" />
      <LogoDisc spinning className="mx-auto size-20" />
      <p className="mt-3 text-xs text-brass">فرع {city}</p>
      <p className="truncate text-sm font-bold text-kofiyeh-cream">على الهوا الآن</p>
      <div dir="ltr" className="mt-2 h-1 overflow-hidden rounded-full bg-kofiyeh-cream/15">
        <div className="h-full rounded-full bg-shemagh-red [animation:shared-playhead_8s_linear_infinite]" />
      </div>
      <p dir="ltr" className="mt-2 font-mono text-[10px] text-flag-green">
        ±0.04 s
      </p>
    </div>
  )
}
