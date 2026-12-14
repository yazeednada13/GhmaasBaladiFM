/* Food from the Ghmaas menu, drawn as small SVG illustrations (original art, not photos). */

const RED = '#c8102e'
const PAPER = '#f6efe3'
const BREAD = '#e2a85a'
const BREAD_DARK = '#b97a35'

export function WrapArt({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 100 120" className={className} aria-hidden>
      <g transform="rotate(-18 50 60)">
        <ellipse cx="50" cy="22" rx="22" ry="9" fill={BREAD} />
        <path d="M28 22 Q30 14 40 12 Q50 8 60 12 Q70 14 72 22" fill={BREAD_DARK} opacity=".5" />
        {/* Filling: chicken, pickles, garlic */}
        <circle cx="42" cy="20" r="4" fill="#d9894a" />
        <circle cx="52" cy="18" r="3.5" fill="#b3541f" />
        <circle cx="60" cy="21" r="3" fill="#6e9a35" />
        <circle cx="47" cy="24" r="2.6" fill="#fff6df" />
        <path d="M28 22 L30 104 Q50 112 70 104 L72 22 Q50 32 28 22Z" fill={PAPER} />
        <path d="M29 58 Q50 66 71 58 L71 72 Q50 80 29 72Z" fill={RED} />
        <text x="50" y="71" textAnchor="middle" fontFamily="var(--font-display)" fontSize="9" fill={PAPER}>
          غماس
        </text>
        <path d="M40 30 L38 100" stroke="#e8dcc6" strokeWidth="1.2" />
      </g>
    </svg>
  )
}

export function FriesArt({ className = '' }: { className?: string }) {
  const fries = [18, 27, 36, 45, 54, 63, 72]
  return (
    <svg viewBox="0 0 100 110" className={className} aria-hidden>
      {fries.map((x, i) => (
        <rect key={x} x={x + 4} y={8 + ((i * 7) % 13)} width="7" height="50" rx="2" fill={i % 2 ? '#f2c14e' : '#e9b23a'} transform={`rotate(${(i - 3) * 4} ${x + 7} 60)`} />
      ))}
      <path d="M14 42 L86 42 L78 104 L22 104Z" fill={RED} />
      <path d="M14 42 L86 42 L84 52 L16 52Z" fill="#9e0c23" />
      <path d="M50 62 l7 7 -7 7 -7 -7z" fill={PAPER} />
      <path d="M22 88 h56" stroke={PAPER} strokeWidth="2" strokeDasharray="4 4" />
    </svg>
  )
}

export function SauceArt({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 80 70" className={className} aria-hidden>
      <path d="M12 24 L68 24 L62 62 Q40 68 18 62Z" fill={PAPER} />
      <ellipse cx="40" cy="24" rx="28" ry="7" fill="#fffaf0" />
      <ellipse cx="40" cy="24" rx="22" ry="4.5" fill="#f1ead8" />
      <path d="M30 22 q5 -6 10 0 q5 -6 10 0" stroke="#e2dccb" strokeWidth="1.5" fill="none" />
      <path d="M16 40 Q40 46 64 40" stroke={RED} strokeWidth="3" fill="none" />
      <text x="40" y="56" textAnchor="middle" fontSize="8" fill="#8c6a4f">
        ثومية
      </text>
    </svg>
  )
}

export function CanArt({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 60 100" className={className} aria-hidden>
      <rect x="10" y="10" width="40" height="84" rx="7" fill={RED} />
      <rect x="10" y="10" width="40" height="8" rx="4" fill="#d9d4cc" />
      <rect x="10" y="86" width="40" height="8" rx="4" fill="#bdb6ab" />
      <path d="M10 46 Q30 36 50 46 L50 60 Q30 50 10 60Z" fill={PAPER} />
      <rect x="16" y="20" width="4" height="60" rx="2" fill="#fff" opacity=".25" />
    </svg>
  )
}

/** The saj dome with a loaf on it and steam rising (the steam drifts with CSS). */
export function SajArt({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 160 120" className={`overflow-visible ${className}`} aria-hidden>
      <g className="steam">
        <path d="M60 40 q-8 -12 0 -22 q8 -10 0 -20" stroke="#f3e9d7" strokeWidth="3" fill="none" strokeLinecap="round" opacity=".5" />
        <path d="M80 36 q-8 -12 0 -22 q8 -10 0 -20" stroke="#f3e9d7" strokeWidth="3" fill="none" strokeLinecap="round" opacity=".4" />
        <path d="M100 40 q-8 -12 0 -22 q8 -10 0 -20" stroke="#f3e9d7" strokeWidth="3" fill="none" strokeLinecap="round" opacity=".5" />
      </g>
      {/* Dome */}
      <path d="M14 86 Q80 34 146 86Z" fill="#2a2420" />
      <path d="M22 84 Q80 44 138 84" fill="none" stroke="#4a403a" strokeWidth="2" />
      {/* Bread on the dome */}
      <path d="M26 82 Q80 40 134 82 Q80 66 26 82Z" fill={BREAD} />
      {[40, 58, 76, 94, 112].map((x, i) => (
        <ellipse key={x} cx={x} cy={70 - (i === 2 ? 8 : i % 2 ? 5 : 1)} rx="4" ry="2" fill={BREAD_DARK} />
      ))}
      {/* Stand and fire */}
      <rect x="30" y="86" width="100" height="6" rx="3" fill="#3a2a1f" />
      <path d="M50 92 l-8 20 M110 92 l8 20" stroke="#3a2a1f" strokeWidth="5" strokeLinecap="round" />
      <g className="flame">
        <path d="M70 112 q4 -14 10 -16 q-2 8 6 16Z" fill="#f28b2c" />
        <path d="M78 112 q2 -8 6 -10 q0 6 3 10Z" fill="#ffd25e" />
      </g>
    </svg>
  )
}

/** A skewer of kebab, for the dancing details. */
export function KebabArt({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 120 40" className={className} aria-hidden>
      <rect x="4" y="18" width="112" height="4" rx="2" fill="#a8a29a" />
      {[16, 38, 60, 82].map((x, i) => (
        <g key={x}>
          <rect x={x} y="10" width="20" height="20" rx="8" fill={i % 2 ? '#8b4521' : '#7b3b1d'} />
          <rect x={x + 3} y="13" width="5" height="3" rx="1.5" fill="#a8552a" />
        </g>
      ))}
      <circle cx="104" cy="20" r="6" fill={RED} />
      <circle cx="104" cy="20" r="3" fill="#e2364b" />
    </svg>
  )
}
