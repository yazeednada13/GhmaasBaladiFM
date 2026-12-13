import type { ReactNode } from 'react'

export type Lamp = 'off' | 'amber' | 'green'

interface Props {
  /** Needle position across the dial, 0..1. */
  needle: number
  /** Small labels printed along the dial (position 0..1). */
  marks?: readonly { at: number; label: string }[]
  /** The brass name plate: main line (flips when its key changes) and a second line. */
  plate: ReactNode
  plateKey?: string
  plateSub?: ReactNode
  lamp: Lamp
  lampLabel: string
  /** Music is playing: the speaker thumps and the tuning knob turns. */
  playing: boolean
  onPower?: () => void
  powerLabel?: string
  className?: string
}

/**
 * The old shop radio of every Jordanian dukkan, in Ghmaas red: a shemagh speaker grille, a tuning dial, a brass name
 * plate, a lamp and two knobs, with the flag flying from its antenna.
 */
export function VintageRadio({ needle, marks = [], plate, plateKey, plateSub, lamp, lampLabel, playing, onPower, powerLabel, className = '' }: Props) {
  const clamped = Math.min(1, Math.max(0, needle))
  const lampColor = lamp === 'green' ? 'text-flag-green bg-flag-green' : lamp === 'amber' ? 'text-sadu bg-sadu' : 'text-transparent bg-coffee/60'

  return (
    <div dir="ltr" className={`relative mx-auto w-full max-w-[30rem] pt-20 ${className}`}>
      {/* Antenna with the flag */}
      <div className="absolute right-[16%] top-0 h-24 w-1.5 origin-bottom rotate-[16deg] rounded-full bg-gradient-to-b from-[#e8d9b5] to-stone" aria-hidden>
        <svg viewBox="0 0 46 28" className="animate-flag absolute -top-1 left-1.5 w-12 drop-shadow">
          <rect width="46" height="9.33" fill="#000" />
          <rect y="9.33" width="46" height="9.33" fill="#fff" />
          <rect y="18.66" width="46" height="9.34" fill="#007a3d" />
          <polygon points="0,0 23,14 0,28" fill="#c8102e" />
          <polygon points="7,11.6 7.7,13.3 9.5,13.4 8.1,14.5 8.6,16.3 7,15.3 5.4,16.3 5.9,14.5 4.5,13.4 6.3,13.3" fill="#fff" />
        </svg>
        <span className="absolute -top-1.5 left-1/2 size-2.5 -translate-x-1/2 rounded-full bg-[#e8d9b5]" />
      </div>

      {/* Leather carry strap */}
      <svg viewBox="0 0 300 60" className="absolute inset-x-[14%] top-9 w-[72%]" aria-hidden>
        <path d="M8 60 C30 4 270 4 292 60" fill="none" stroke="#3a2a1f" strokeWidth="12" strokeLinecap="round" />
        <path d="M8 60 C30 4 270 4 292 60" fill="none" stroke="#5a4331" strokeWidth="4" strokeDasharray="2 7" strokeLinecap="round" />
      </svg>

      {/* Body */}
      <div className="relative rounded-[2.2rem] border-b-[10px] border-radio-red bg-shemagh-red p-3.5 shadow-[0_30px_60px_-20px_rgb(30_22_17/0.7),inset_0_2px_0_rgb(255_255_255/0.25)] sm:p-4">
        <div className="bg-shemagh-cream pointer-events-none absolute inset-0 rounded-[2.2rem] opacity-[0.07]" aria-hidden />
        <div className="relative grid grid-cols-[1fr_1.2fr] gap-3 sm:gap-4">
          {/* Speaker: a cream grille woven like the shemagh */}
          <div className="relative aspect-square overflow-hidden rounded-[1.5rem] bg-paper shadow-[inset_0_4px_12px_rgb(30_22_17/0.35)] ring-4 ring-radio-red/60">
            <div className={`bg-shemagh absolute -inset-2 opacity-80 ${playing ? 'animate-thump' : ''}`} aria-hidden />
            <div className="absolute inset-0 bg-[radial-gradient(circle,transparent_40%,rgb(30_22_17/0.25))]" aria-hidden />
            <div className="absolute inset-0 grid place-items-center">
              <span className="grid size-[42%] place-items-center rounded-full bg-gradient-to-br from-[#e9c876] via-sadu to-[#8f6218] shadow-[0_3px_8px_rgb(30_22_17/0.45),inset_0_1px_0_rgb(255_255_255/0.5)]">
                <span className="font-display text-[clamp(0.85rem,3.4vw,1.35rem)] leading-none text-radio-red">غماس</span>
              </span>
            </div>
          </div>

          <div className="flex min-w-0 flex-col gap-2.5 sm:gap-3">
            {/* Tuning dial */}
            <div className="relative h-[4.5rem] overflow-hidden rounded-xl bg-coffee shadow-[inset_0_3px_10px_rgb(0_0_0/0.6)] sm:h-20">
              <div className="absolute inset-x-3 top-2 flex justify-between" aria-hidden>
                {Array.from({ length: 21 }, (_, i) => (
                  <span key={i} className={`w-px bg-paper/50 ${i % 5 === 0 ? 'h-3' : 'h-1.5'}`} />
                ))}
              </div>
              {marks.map((m) => (
                <span
                  key={m.label}
                  dir="rtl"
                  className="absolute bottom-2 -translate-x-1/2 whitespace-nowrap text-[9px] text-paper/55 sm:text-[10px]"
                  style={{ left: `calc(12px + (100% - 24px) * ${m.at})` }}
                >
                  {m.label}
                </span>
              ))}
              <span
                className="absolute inset-y-1.5 w-[3px] -translate-x-1/2 rounded-full bg-shemagh-red shadow-[0_0_10px_2px_rgb(200_16_46/0.8)] transition-[left] duration-500 ease-out-soft motion-reduce:transition-none"
                style={{ left: `calc(12px + (100% - 24px) * ${clamped})` }}
                aria-hidden
              />
              <div className="absolute inset-0 bg-gradient-to-b from-white/10 to-transparent" aria-hidden />
            </div>

            {/* Brass name plate */}
            <div dir="rtl" className="min-h-[3.6rem] rounded-lg bg-gradient-to-b from-[#ecd08a] to-sadu px-3 py-1.5 text-start text-ink shadow-[inset_0_1px_0_rgb(255_255_255/0.6),0_2px_4px_rgb(30_22_17/0.35)]" aria-live="polite">
              <p key={plateKey} className="animate-sign-flip truncate font-display text-[clamp(0.85rem,3.6vw,1.15rem)] leading-snug">
                {plate}
              </p>
              {plateSub && <p className="truncate text-[11px] text-ink/70 sm:text-xs">{plateSub}</p>}
            </div>

            {/* Lamp and knobs */}
            <div className="mt-auto flex items-center justify-between gap-2">
              <span className="flex items-center gap-1.5" title={lampLabel}>
                <span className={`size-3 rounded-full ring-2 ring-radio-red ${lampColor} ${lamp === 'off' ? '' : 'animate-lamp'}`} />
                <span dir="rtl" className="text-[10px] text-paper/85 sm:text-[11px]">
                  {lampLabel}
                </span>
              </span>
              <span className="flex items-center gap-2.5">
                <Knob turn={clamped * 270} />
                {onPower ? (
                  <button
                    type="button"
                    onClick={onPower}
                    aria-label={powerLabel}
                    title={powerLabel}
                    className="rounded-full transition hover:brightness-110 focus-visible:outline-3 focus-visible:outline-offset-2 focus-visible:outline-paper active:scale-95"
                  >
                    <Knob turn={playing ? 120 : 0} power />
                  </button>
                ) : (
                  <Knob turn={playing ? 120 : 0} power />
                )}
              </span>
            </div>
          </div>
        </div>
      </div>

      {/* Feet */}
      <div className="flex justify-between px-12" aria-hidden>
        <span className="h-2.5 w-10 rounded-b-lg bg-coffee/80" />
        <span className="h-2.5 w-10 rounded-b-lg bg-coffee/80" />
      </div>
    </div>
  )
}

function Knob({ turn, power = false }: { turn: number; power?: boolean }) {
  return (
    <span
      className={`relative block rounded-full bg-[conic-gradient(from_0deg,#e9c876,#8f6218,#e9c876,#8f6218,#e9c876)] shadow-[0_3px_6px_rgb(30_22_17/0.5)] ${power ? 'size-11 sm:size-12' : 'size-9 sm:size-10'}`}
      aria-hidden
    >
      <span
        className="absolute inset-1.5 rounded-full bg-gradient-to-br from-[#f1dc9f] to-sadu transition-transform duration-700 ease-out-soft motion-reduce:transition-none"
        style={{ transform: `rotate(${turn}deg)` }}
      >
        <span className="absolute left-1/2 top-0.5 h-2.5 w-1 -translate-x-1/2 rounded-full bg-radio-red" />
      </span>
    </span>
  )
}
