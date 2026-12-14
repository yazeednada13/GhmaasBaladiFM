/** The official Ghmaas Baladi logo, used as supplied (red square with the emblem and the wordmark). */
export const LOGO_SRC = '/brand/ghmaas-logo.jpg'

export function BrandLogo({ className = '' }: { className?: string }) {
  return <img src={LOGO_SRC} alt="شعار غماس بلدي" className={`aspect-square object-cover ${className}`} width={600} height={600} decoding="async" />
}

/**
 * Just the round emblem from the logo (the pan with the two wraps), cropped from the same file, for small round
 * spots such as the radio speaker. The emblem's circle sits at (300, 212) with a radius of about 150 in the 600px file.
 */
export function BrandEmblem({ className = '' }: { className?: string }) {
  return (
    <span className={`relative block aspect-square overflow-hidden rounded-full bg-[#b3141f] ${className}`}>
      <img src={LOGO_SRC} alt="" aria-hidden className="absolute left-[-50%] top-[-20.7%] w-[200%] max-w-none" decoding="async" />
    </span>
  )
}
