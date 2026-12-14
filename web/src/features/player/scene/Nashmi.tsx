import { useId, type ReactNode } from 'react'

/*
 * Original 2D characters in the spirit of the Ghmaas ads: young Jordanian men in a red shemagh with a black agal
 * and a black thobe. Drawn as layered SVG with separate head, arms and body so CSS can make them dance on the beat
 * (.nashmi-* classes in index.css; the dance only runs while the stage has data-playing).
 */

const SKIN = '#c98a5e'
const SKIN_SHADE = '#a96c44'
const HAIR = '#22170f'
const THOBE = '#1c1714'
const THOBE_LIGHT = '#33291f'
const AGAL = '#0d0d0d'

export type NashmiLook = 'beard' | 'moustache' | 'young'

interface Props {
  look: NashmiLook
  /** Something held in the right hand (drawn in the hand's coordinates, roughly 40x40 around 0,0). */
  holding?: ReactNode
  className?: string
  /** Delay so two characters do not move as one. */
  offset?: number
}

/** The shemagh pattern used on the headcloth, defined once per character instance. */
function ShemaghDefs({ id }: { id: string }) {
  return (
    <defs>
      <pattern id={id} width="7" height="7" patternUnits="userSpaceOnUse" patternTransform="rotate(8)">
        <rect width="7" height="7" fill="#f6efe3" />
        <path d="M0 .5h7M.5 0v7" stroke="#c8102e" strokeWidth=".9" />
        <path d="M0 0l7 7M7 0L0 7" stroke="#c8102e" strokeWidth=".45" />
        <path d="M3.5 2.4l1.1 1.1-1.1 1.1-1.1-1.1z" fill="#c8102e" />
      </pattern>
      <linearGradient id={`${id}-thobe`} x1="0" x2="1">
        <stop offset="0" stopColor={THOBE} />
        <stop offset=".55" stopColor={THOBE_LIGHT} />
        <stop offset="1" stopColor={THOBE} />
      </linearGradient>
    </defs>
  )
}

export function Nashmi({ look, holding, className = '', offset = 0 }: Props) {
  // Unique per instance: a pattern defined inside a hidden copy (display:none) would not paint in a visible one.
  const pat = `shm-${useId().replace(/:/g, '')}`
  return (
    <svg viewBox="0 0 140 240" className={`nashmi overflow-visible ${className}`} style={{ animationDelay: `${offset}s` }} aria-hidden>
      <ShemaghDefs id={pat} />
      <ellipse cx="70" cy="234" rx="44" ry="6" fill="#000" opacity=".25" />

      <g className="nashmi-body" style={{ animationDelay: `${offset}s` }}>
        {/* Shemagh tails falling behind the shoulders */}
        <path d="M44 74 Q30 104 36 136 L54 132 Q48 100 54 80Z" fill={`url(#${pat})`} />
        <path d="M96 74 Q110 104 104 136 L86 132 Q92 100 86 80Z" fill={`url(#${pat})`} />
        <path d="M36 136 l18 -4" stroke="#c8102e" strokeWidth="2" />
        <path d="M104 136 l-18 -4" stroke="#c8102e" strokeWidth="2" />

        {/* Thobe */}
        <path d="M44 106 Q36 160 30 230 L110 230 Q104 160 96 106 Q70 96 44 106Z" fill={`url(#${pat}-thobe)`} />
        <path d="M70 108 V228" stroke="#0a0807" strokeWidth="1.2" opacity=".6" />
        <path d="M62 104 Q70 114 78 104" fill="none" stroke="#0a0807" strokeWidth="1.5" />
        <circle cx="70" cy="118" r="1.4" fill="#5a4a3c" />
        <circle cx="70" cy="128" r="1.4" fill="#5a4a3c" />
        {/* Shoes */}
        <ellipse cx="54" cy="231" rx="11" ry="4.5" fill="#3b2a1e" />
        <ellipse cx="86" cy="231" rx="11" ry="4.5" fill="#3b2a1e" />

        {/* Left arm (waves) */}
        <g className="nashmi-arm-l" style={{ animationDelay: `${offset}s` }}>
          <path d="M46 108 Q30 136 30 166 L44 168 Q44 140 56 116Z" fill={THOBE_LIGHT} />
          <circle cx="37" cy="172" r="7" fill={SKIN} />
        </g>

        {/* Right arm (holds something) */}
        <g className="nashmi-arm-r" style={{ animationDelay: `${offset}s` }}>
          <path d="M94 108 Q110 134 112 160 L98 164 Q96 138 84 116Z" fill={THOBE_LIGHT} />
          <circle cx="105" cy="166" r="7" fill={SKIN} />
          {holding && <g transform="translate(105 160)">{holding}</g>}
        </g>

        {/* Head */}
        <g className="nashmi-head" style={{ animationDelay: `${offset}s` }}>
          <rect x="62" y="90" width="16" height="16" rx="4" fill={SKIN_SHADE} />
          <ellipse cx="70" cy="74" rx="19" ry="22" fill={SKIN} />
          {/* Eyes and brows */}
          <ellipse cx="63" cy="72" rx="2.1" ry="2.6" fill="#1a1210" />
          <ellipse cx="77" cy="72" rx="2.1" ry="2.6" fill="#1a1210" />
          <circle cx="63.7" cy="71.2" r=".7" fill="#fff" />
          <circle cx="77.7" cy="71.2" r=".7" fill="#fff" />
          <path d="M58 66 q5 -3 9 0" stroke={HAIR} strokeWidth="2.4" fill="none" strokeLinecap="round" />
          <path d="M73 66 q5 -3 9 0" stroke={HAIR} strokeWidth="2.4" fill="none" strokeLinecap="round" />
          <path d="M70 74 q-3 6 0 8.5 q2 .8 3 -.4" stroke={SKIN_SHADE} strokeWidth="1.6" fill="none" strokeLinecap="round" />
          {look === 'beard' && (
            <path d="M51 74 Q51 100 70 105 Q89 100 89 74 Q86 87 79 89 Q70 85 61 89 Q54 87 51 74Z" fill={HAIR} />
          )}
          {look === 'young' && <path d="M56 86 Q70 100 84 86 Q78 96 70 97 Q62 96 56 86Z" fill={HAIR} opacity=".55" />}
          <path d="M59 85 Q70 79 81 85 Q75 88 70 86 Q65 88 59 85Z" fill={HAIR} />
          <path d="M64 91 Q70 96 76 91" stroke={look === 'beard' ? '#e9c3a6' : '#7a2a1e'} strokeWidth="1.8" fill="none" strokeLinecap="round" />

          {/* Shemagh framing the face */}
          <path d="M44 86 Q38 46 70 40 Q102 46 96 86 L91 88 Q92 58 70 55 Q48 58 49 88Z" fill={`url(#${pat})`} />
          <path d="M49 88 Q48 58 70 55 Q92 58 91 88" fill="none" stroke="#e8dcc6" strokeWidth="1.2" />
          {/* Agal: two black cords */}
          <ellipse cx="70" cy="47" rx="24" ry="6.5" fill="none" stroke={AGAL} strokeWidth="3.6" />
          <ellipse cx="70" cy="52.5" rx="25" ry="6.5" fill="none" stroke={AGAL} strokeWidth="3.6" />
        </g>
      </g>
    </svg>
  )
}

/** A Ghmaas wrap in its red-and-white paper, to put in a character's hand. */
export function HeldWrap() {
  return (
    <g transform="rotate(-35)">
      <rect x="-7" y="-26" width="14" height="30" rx="3" fill="#f6efe3" />
      <rect x="-7" y="-12" width="14" height="6" fill="#c8102e" />
      <ellipse cx="0" cy="-26" rx="7" ry="3" fill="#e2a85a" />
      <circle cx="-2" cy="-27" r="1.4" fill="#b3141f" />
      <circle cx="2.5" cy="-26" r="1.1" fill="#5e8c31" />
    </g>
  )
}

/** A small tray of kebab, to put in a character's hand. */
export function HeldTray() {
  return (
    <g transform="translate(-4 -8)">
      <ellipse cx="0" cy="0" rx="18" ry="5" fill="#6b4a2f" />
      <ellipse cx="0" cy="-2" rx="15" ry="3.6" fill="#8a5d39" />
      <rect x="-11" y="-6" width="9" height="3.4" rx="1.7" fill="#7b3b1d" />
      <rect x="0" y="-7" width="10" height="3.4" rx="1.7" fill="#8b4521" />
      <circle cx="-4" cy="-8" r="1.6" fill="#c8102e" />
      <circle cx="6" cy="-9" r="1.3" fill="#5e8c31" />
    </g>
  )
}
