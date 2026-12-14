/* The night behind the counter: Amman's hills with lit windows, the Citadel, the moon and festival string lights. */

const WINDOW = '#f2c14e'

function houses(seed: number, count: number, baseline: (x: number) => number, width: number) {
  return Array.from({ length: count }, (_, i) => {
    const x = (i / count) * width + ((i * seed) % 7)
    const h = 14 + ((i * seed * 3) % 22)
    const w = 18 + ((i * 5) % 10)
    const y = baseline(x) - h
    const lit = [(i * seed) % 3 === 0, (i * seed + 1) % 4 === 0]
    return { x, y, w, h, lit }
  })
}

export function AmmanNight({ className = '' }: { className?: string }) {
  const far = (x: number) => 200 - Math.sin(x / 190) * 38 - Math.sin(x / 70) * 8
  const near = (x: number) => 250 - Math.sin(x / 240 + 2) * 30
  const farHouses = houses(7, 52, far, 1200)
  const nearHouses = houses(11, 40, near, 1200)

  return (
    <svg viewBox="0 0 1200 300" preserveAspectRatio="xMidYMax slice" className={className} aria-hidden>
      {/* Far hill */}
      <path d={`M0 300 ${Array.from({ length: 61 }, (_, i) => `L${i * 20} ${far(i * 20)}`).join(' ')} L1200 300Z`} fill="#2b2019" />
      {farHouses.map((h) => (
        <g key={`f${h.x}`}>
          <rect x={h.x} y={h.y} width={h.w} height={h.h + 8} fill="#3a2c22" />
          {h.lit[0] && <rect x={h.x + 4} y={h.y + 5} width="4" height="4" fill={WINDOW} opacity=".75" />}
          {h.lit[1] && <rect x={h.x + h.w - 8} y={h.y + 5} width="4" height="4" fill={WINDOW} opacity=".55" />}
        </g>
      ))}
      {/* The Citadel columns on the far hill */}
      <g fill="#4a382b">
        <rect x="868" y="96" width="62" height="7" />
        <rect x="874" y="103" width="11" height="60" />
        <rect x="912" y="103" width="11" height="60" />
      </g>
      {/* Near hill */}
      <path d={`M0 300 ${Array.from({ length: 61 }, (_, i) => `L${i * 20} ${near(i * 20)}`).join(' ')} L1200 300Z`} fill="#221913" />
      {nearHouses.map((h) => (
        <g key={`n${h.x}`}>
          <rect x={h.x} y={h.y} width={h.w + 4} height={h.h + 10} fill="#2e231b" />
          {h.lit[0] && <rect x={h.x + 5} y={h.y + 6} width="5" height="5" fill={WINDOW} />}
          {h.lit[1] && <rect x={h.x + h.w - 6} y={h.y + 6} width="5" height="5" fill={WINDOW} opacity=".8" />}
        </g>
      ))}
    </svg>
  )
}

/** Festival lights strung across the top, twinkling in turn. */
export function StringLights({ className = '' }: { className?: string }) {
  const colors = ['#f2c14e', '#c8102e', '#f3e9d7', '#007a3d']
  // Two sagging spans: quadratic curves from (0,8) to (600,8) and (600,8) to (1200,8), lowest point y=58.
  const point = (t: number, x0: number) => ({ x: x0 + t * 600, y: 8 + 4 * 50 * t * (1 - t) })
  const bulbs = [0, 600].flatMap((x0) => Array.from({ length: 13 }, (_, i) => point((i + 0.5) / 13, x0)))
  return (
    <svg viewBox="0 0 1200 80" preserveAspectRatio="none" className={className} aria-hidden>
      <path d="M0 8 Q300 108 600 8 Q900 108 1200 8" fill="none" stroke="#5a4331" strokeWidth="2" />
      {bulbs.map((b, i) => (
        <g key={`${b.x}`}>
          <line x1={b.x} y1={b.y} x2={b.x} y2={b.y + 6} stroke="#5a4331" strokeWidth="2" />
          <circle cx={b.x} cy={b.y + 12} r="9" fill={colors[i % colors.length]} opacity=".25" className="bulb" style={{ animationDelay: `${(i % 6) * 0.27}s` }} />
          <circle cx={b.x} cy={b.y + 12} r="5" fill={colors[i % colors.length]} className="bulb" style={{ animationDelay: `${(i % 6) * 0.27}s` }} />
        </g>
      ))}
    </svg>
  )
}

/** A crescent moon with a few stars. */
export function Moon({ className = '' }: { className?: string }) {
  return (
    <svg viewBox="0 0 120 80" className={className} aria-hidden>
      <path d="M52 10 a26 26 0 1 0 22 40 a22 22 0 1 1 -22 -40z" fill="#f3e9d7" opacity=".9" />
      {[
        [96, 14],
        [110, 40],
        [86, 58],
        [14, 64],
      ].map(([x = 0, y = 0]) => (
        <circle key={`${x}-${y}`} cx={x} cy={y} r="1.6" fill="#f3e9d7" className="bulb" style={{ animationDelay: `${(x % 5) * 0.3}s` }} />
      ))}
    </svg>
  )
}
