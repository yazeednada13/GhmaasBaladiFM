/* Meals from the Ghmaas menu ("منيوم" highlight on the restaurant's Instagram), cut out as stickers. */

interface MenuItem {
  file: string
  name: string
  section: 'صواني' | 'مشاوي'
}

const MENU: MenuItem[] = [
  { file: 'kofta-tomato', name: 'صينية كفتة بندورة', section: 'صواني' },
  { file: 'kebab-kilo', name: 'كيلو كباب', section: 'مشاوي' },
  { file: 'kofta-tahini', name: 'صينية كفتة بطحينية', section: 'صواني' },
  { file: 'shish-tawook', name: 'شيش طاووق', section: 'مشاوي' },
  { file: 'zahra-tahini', name: 'صينية زهرة وطحينية', section: 'صواني' },
  { file: 'mixed-grill', name: 'كيلو مشكّل', section: 'مشاوي' },
  { file: 'eggplant-tray', name: 'صينية منزّلة بيتنجان', section: 'صواني' },
  { file: 'fawaregh', name: 'صينية فوارغ', section: 'صواني' },
  { file: 'potato-tray', name: 'صينية بطاطا', section: 'صواني' },
]

const byFile = (file: string): MenuItem => MENU.find((m) => m.file === file) ?? { file, name: '', section: 'صواني' }

interface StickerProps {
  file: string
  /** Degrees; stickers are never quite straight. */
  tilt?: number
  className?: string
  size?: 'sm' | 'md'
}

/** One meal as a die-cut sticker with its name on a paper tag. */
export function Sticker({ file, tilt = 0, className = '', size = 'md' }: StickerProps) {
  const item = byFile(file)
  return (
    <figure
      className={`group flex flex-col items-center transition-transform duration-300 hover:z-10 hover:-translate-y-1 hover:rotate-0 motion-reduce:transition-none ${className}`}
      style={{ rotate: `${tilt}deg` }}
    >
      <img
        src={`/menu/${item.file}.webp`}
        alt={item.name}
        width={240}
        height={240}
        loading="lazy"
        decoding="async"
        className={`h-auto drop-shadow-[0_10px_14px_rgb(0_0_0/0.35)] transition-transform duration-300 group-hover:scale-105 motion-reduce:transition-none ${size === 'sm' ? 'w-24 xl:w-28' : 'w-32 sm:w-36'}`}
      />
      <figcaption
        className={`-mt-3 whitespace-nowrap rounded-md bg-paper px-2.5 py-1 font-display text-ink shadow-[0_3px_0_#c9b796] ${size === 'sm' ? 'text-xs' : 'text-sm'}`}
        style={{ rotate: `${-tilt * 1.4}deg` }}
      >
        {item.name}
      </figcaption>
    </figure>
  )
}

const TILTS = [-6, 4, -3, 7, -5, 3, -7, 5, -2]

/** The menu as a sticker board, the way a shop wall collects them. */
export function MenuBoard() {
  return (
    <section className="relative overflow-hidden bg-paper text-ink" aria-labelledby="menu-board">
      <div className="bg-shemagh absolute inset-0 opacity-[0.06]" aria-hidden />
      <div className="relative mx-auto max-w-7xl px-4 py-10 sm:px-6">
        <div className="flex flex-wrap items-end justify-between gap-2">
          <div>
            <h2 id="menu-board" className="brush inline-block px-5 py-1 font-display text-3xl text-paper">
              من منيو غماس
            </h2>
            <p className="mt-3 text-sm text-stone">صواني ومشاوي على أصولها، والراديو شغّال جنبها.</p>
          </div>
        </div>
        <ul className="mt-8 grid grid-cols-2 justify-items-center gap-x-4 gap-y-8 sm:grid-cols-3 lg:grid-cols-5">
          {MENU.map((item, i) => (
            <li key={item.file}>
              <Sticker file={item.file} tilt={TILTS[i % TILTS.length] ?? 0} />
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}
