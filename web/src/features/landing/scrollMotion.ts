import { useCallback } from 'react'

/**
 * Scroll-linked motion without a library. Each tracked element gets a CSS variable `--p` from 0 to 1 that
 * the stylesheet turns into transforms, so nothing re-renders while scrolling. One passive listener and one
 * animation frame per scroll serve every element on the page.
 *
 * - `enter`: 0 when the element's top reaches the bottom of the screen, 1 when it is a quarter from the top.
 * - `exit`: 0 while the element fills the top of the screen, 1 once it has scrolled fully out above.
 *
 * With reduced motion the variable is fixed at 1 (the finished state) and nothing listens to scroll.
 */
export type Mode = 'enter' | 'exit'

interface Tracked {
  mode: Mode
  onProgress: ((p: number) => void) | undefined
}

const tracked = new Map<HTMLElement, Tracked>()
let frame = 0

const reducedMotion = () => typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

const clamp01 = (n: number) => Math.min(1, Math.max(0, n))

function progressOf(el: HTMLElement, mode: Mode) {
  const rect = el.getBoundingClientRect()
  const vh = window.innerHeight || 1
  return mode === 'exit' ? clamp01(-rect.top / Math.max(rect.height, 1)) : clamp01((vh - rect.top) / (vh * 0.75))
}

function update() {
  frame = 0
  for (const [el, { mode, onProgress }] of tracked) {
    const p = progressOf(el, mode)
    el.style.setProperty('--p', p.toFixed(4))
    onProgress?.(p)
  }
}

const schedule = () => {
  if (!frame) frame = requestAnimationFrame(update)
}

function track(el: HTMLElement, entry: Tracked) {
  if (tracked.size === 0) {
    window.addEventListener('scroll', schedule, { passive: true })
    window.addEventListener('resize', schedule, { passive: true })
  }
  tracked.set(el, entry)
  schedule()
}

function untrack(el: HTMLElement) {
  tracked.delete(el)
  if (tracked.size === 0) {
    window.removeEventListener('scroll', schedule)
    window.removeEventListener('resize', schedule)
  }
}

/** A ref callback that drives `--p` on the element (and calls `onProgress`, for text such as a counter). */
export function useScrollProgress(mode: Mode = 'enter', onProgress?: (p: number) => void) {
  return useCallback(
    (el: HTMLElement | null) => {
      if (!el) return
      if (reducedMotion()) {
        el.style.setProperty('--p', '1')
        onProgress?.(1)
        return
      }
      track(el, { mode, onProgress })
      return () => untrack(el)
    },
    [mode, onProgress],
  )
}

/** A ref callback that sets `data-in` the first time the element is well inside the screen (one-off moments). */
export function useInView(threshold = 0.4) {
  return useCallback(
    (el: HTMLElement | null) => {
      if (!el) return
      if (reducedMotion() || !('IntersectionObserver' in window)) {
        el.dataset.in = ''
        return
      }
      const observer = new IntersectionObserver(
        (entries) => {
          if (entries.some((e) => e.isIntersecting)) {
            el.dataset.in = ''
            observer.disconnect()
          }
        },
        { threshold },
      )
      observer.observe(el)
      return () => observer.disconnect()
    },
    [threshold],
  )
}
