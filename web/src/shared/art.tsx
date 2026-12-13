/* Original line art for the brand: Jordanian landmarks, a map of the branches and the station disc.
   Everything is inline SVG drawn from simple shapes, so it scales, themes with CSS and costs no image requests. */

const CREAM = 'var(--color-kofiyeh-cream)'
const RED = 'var(--color-shemagh-red)'
const BLACK = 'var(--color-thobe-black)'
const GREEN = 'var(--color-flag-green)'
// Landmarks are themed by the parent: set --lm-main / --lm-accent / --lm-hole (defaults suit a dark background).
const LM_MAIN = 'var(--lm-main, var(--color-kofiyeh-cream))'
const LM_ACCENT = 'var(--lm-accent, var(--color-petra-rose))'
const LM_HOLE = 'var(--lm-hole, var(--color-thobe-black))'

/** Houses on Amman's hills, the Citadel, Petra's Treasury, Jerash's arch, Wadi Rum and the Aqaba flagpole. */
export function Landmarks({ className = '' }: { className?: string }) {
  const houses = Array.from({ length: 22 }, (_, i) => {
    const x = 8 + i * 11.5
    const hill = 150 - Math.sin((i / 21) * Math.PI) * 55
    const h = 14 + ((i * 7) % 4) * 6
    return { x, y: hill + ((i * 5) % 3) * 8, h }
  })

  return (
    <svg viewBox="0 0 1200 220" className={className} role="img" aria-label="معالم من الأردن: جبال عمّان، القلعة، البترا، جرش، وادي رم والعقبة" preserveAspectRatio="xMidYMax meet">
      {/* Amman: white houses climbing the hills */}
      <path d="M0 220 Q70 105 140 140 Q205 95 280 220Z" fill={LM_MAIN} opacity=".12" />
      {houses.map((h) => (
        <g key={h.x}>
          <rect x={h.x} y={h.y} width="10" height={h.h} fill={LM_MAIN} opacity=".85" />
          <rect x={h.x + 3} y={h.y + 4} width="3" height="3" fill={LM_HOLE} opacity=".7" />
        </g>
      ))}
      {houses.map((h) => (
        <rect key={`base-${h.x}`} x={h.x} y={h.y + h.h} width="10" height={220 - h.y - h.h} fill={LM_MAIN} opacity=".18" />
      ))}

      {/* Amman Citadel: the two standing columns of the Temple of Hercules */}
      <rect x="282" y="205" width="104" height="15" fill={LM_MAIN} opacity=".5" />
      <rect x="294" y="64" width="76" height="10" fill={LM_MAIN} />
      {[300, 344].map((x) => (
        <g key={x} fill={LM_MAIN}>
          <rect x={x - 4} y="74" width="24" height="8" />
          <rect x={x} y="82" width="16" height="123" />
        </g>
      ))}

      {/* Petra: the Treasury carved into rose rock */}
      <path d="M455 220 L466 58 Q520 26 592 38 Q664 24 708 66 L724 220Z" fill={LM_ACCENT} opacity=".45" />
      <g fill={LM_MAIN}>
        <rect x="520" y="140" width="150" height="80" />
        <polygon points="512,140 595,110 678,140" />
        <rect x="524" y="70" width="40" height="42" />
        <rect x="626" y="70" width="40" height="42" />
        <polygon points="518,70 544,56 564,70" />
        <polygon points="626,70 646,56 672,70" />
        <rect x="575" y="64" width="40" height="48" />
        <polygon points="575,64 595,44 615,64" />
        <circle cx="595" cy="39" r="5" />
      </g>
      <g fill={LM_ACCENT} opacity=".8">
        {[531, 553, 627, 649].map((x) => (
          <rect key={x} x={x} y="150" width="6" height="70" />
        ))}
        <rect x="585" y="168" width="20" height="52" />
      </g>

      {/* Jerash: Hadrian's Arch */}
      <rect x="754" y="104" width="152" height="9" fill={LM_MAIN} />
      <rect x="760" y="113" width="140" height="107" fill={LM_MAIN} />
      <g fill={LM_HOLE}>
        <path d="M814 220 V160 A16 16 0 0 1 846 160 V220Z" />
        <path d="M776 220 V182 A10 10 0 0 1 796 182 V220Z" />
        <path d="M864 220 V182 A10 10 0 0 1 884 182 V220Z" />
      </g>

      {/* Wadi Rum: sandstone mesas */}
      <polygon points="920,220 934,128 962,118 990,132 1004,220" fill={LM_ACCENT} />
      <polygon points="978,220 998,150 1040,138 1072,154 1090,220" fill={LM_ACCENT} opacity=".75" />

      {/* Aqaba: the sea and the flagpole */}
      <path d="M1096 214 q12 -8 24 0 t24 0 t24 0 t24 0 t24 0" fill="none" stroke={LM_MAIN} strokeWidth="3" opacity=".5" />
      <rect x="1148" y="26" width="4" height="190" fill={LM_MAIN} />
      <g transform="translate(1152 30)">
        <rect width="46" height="9" fill="#000" />
        <rect y="9" width="46" height="9" fill="#fff" />
        <rect y="18" width="46" height="9" fill={GREEN} />
        <polygon points="0,0 22,13.5 0,27" fill={RED} />
        <circle cx="7" cy="13.5" r="2.2" fill="#fff" />
      </g>
    </svg>
  )
}

/** Longitude/latitude to the map's SVG coordinates (simple equirectangular projection, good enough at this size). */
const project = ([lon, lat]: readonly [number, number]) => [(lon - 34.8) * 70, (33.5 - lat) * 92] as const

const BORDER: readonly (readonly [number, number])[] = [
  [35.57, 32.65], [35.76, 32.74], [36.4, 32.38], [36.84, 32.31], [38.79, 33.37], [39.3, 32.23], [38.99, 32.0],
  [37.0, 31.5], [37.98, 30.5], [37.5, 30.0], [36.75, 29.87], [36.07, 29.19], [34.96, 29.36], [35.15, 30.0],
  [35.42, 31.1], [35.55, 31.75], [35.55, 32.39],
]

const BRANCH_CITIES = [
  { name: 'إربد', at: [35.85, 32.55], east: false },
  { name: 'جرش', at: [35.9, 32.28], east: true },
  { name: 'الزرقاء', at: [36.09, 32.07], east: true },
  { name: 'مادبا', at: [35.79, 31.72], east: false },
  { name: 'الكرك', at: [35.7, 31.18], east: false },
  { name: 'البترا', at: [35.44, 30.33], east: false },
  { name: 'العقبة', at: [35.0, 29.53], east: false },
] as const

const AMMAN = [35.93, 31.95] as const

/** Jordan with red threads drawn from the studio in Amman to every branch (animated by the parent's .is-visible). */
export function JordanMap({ className = '' }: { className?: string }) {
  const [hx, hy] = project(AMMAN)
  const outline = BORDER.map((p) => project(p).join(',')).join(' ')
  return (
    <svg viewBox="-60 -10 380 400" className={className} role="img" aria-label="خريطة الأردن: البث يطلع من عمّان لكل الفروع">
      <polygon points={outline} fill={CREAM} fillOpacity=".06" stroke={CREAM} strokeOpacity=".35" strokeWidth="1.5" strokeLinejoin="round" />
      {BRANCH_CITIES.map((c, i) => {
        const [x, y] = project(c.at)
        const mx = (hx + x) / 2 + (y - hy) * 0.25
        const my = (hy + y) / 2 - (x - hx) * 0.25
        return (
          <g key={c.name}>
            <path
              d={`M${hx} ${hy} Q${mx} ${my} ${x} ${y}`}
              pathLength={400}
              className="thread"
              style={{ transitionDelay: `${i * 120}ms` }}
              fill="none"
              stroke={RED}
              strokeWidth="2"
              strokeLinecap="round"
            />
            <circle cx={x} cy={y} r="4" fill={CREAM} />
            <text x={c.east ? x + 8 : x - 8} y={y + 4} direction="ltr" textAnchor={c.east ? 'start' : 'end'} fontSize="12" fill={CREAM} fillOpacity=".8">
              {c.name}
            </text>
          </g>
        )
      })}
      <circle cx={hx} cy={hy} r="9" fill={RED} className="animate-ring-pulse" style={{ transformOrigin: `${hx}px ${hy}px` }} />
      <circle cx={hx} cy={hy} r="5" fill={CREAM} />
      <text x={hx - 14} y={hy + 5} direction="ltr" textAnchor="end" fontSize="13" fontWeight="700" fill={CREAM}>
        عمّان · الاستوديو
      </text>
    </svg>
  )
}

/** The station disc: a red record with a shemagh-knot ring and the wordmark. */
export function LogoDisc({ spinning = false, className = '' }: { spinning?: boolean; className?: string }) {
  const knots = Array.from({ length: 36 }, (_, i) => (i / 36) * Math.PI * 2)
  return (
    <svg viewBox="0 0 200 200" className={className} aria-hidden>
      <g className={spinning ? 'animate-spin-slow' : ''} style={{ transformOrigin: '100px 100px' }}>
        <circle cx="100" cy="100" r="96" fill={RED} />
        {[86, 76, 66].map((r) => (
          <circle key={r} cx="100" cy="100" r={r} fill="none" stroke={BLACK} strokeOpacity=".18" strokeWidth="1" />
        ))}
        {knots.map((a) => (
          <rect
            key={a}
            x={100 + Math.cos(a) * 90 - 3}
            y={100 + Math.sin(a) * 90 - 3}
            width="6"
            height="6"
            fill={CREAM}
            transform={`rotate(45 ${100 + Math.cos(a) * 90} ${100 + Math.sin(a) * 90})`}
          />
        ))}
        <circle cx="100" cy="100" r="44" fill={CREAM} />
        <text x="100" y="104" textAnchor="middle" fontFamily="var(--font-display)" fontSize="30" fontWeight="700" fill={RED}>
          غماس
        </text>
        <text x="100" y="128" textAnchor="middle" fontSize="12" letterSpacing="3" fill={BLACK}>
          FM
        </text>
      </g>
    </svg>
  )
}
