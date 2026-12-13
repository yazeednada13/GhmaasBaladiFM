const AMMAN = 'Asia/Amman'

export function formatDuration(ms: number): string {
  const total = Math.max(0, Math.round(ms / 1000))
  const h = Math.floor(total / 3600)
  const m = Math.floor((total % 3600) / 60)
  const s = total % 60
  return h > 0 ? `${h}:${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}` : `${m}:${String(s).padStart(2, '0')}`
}

export function formatAmmanTime(iso: string, withDay = false): string {
  return new Intl.DateTimeFormat('ar-JO', {
    timeZone: AMMAN,
    hour: 'numeric',
    minute: '2-digit',
    ...(withDay ? { weekday: 'long' } : {}),
  }).format(new Date(iso))
}

export function formatDateTime(iso: string): string {
  return new Intl.DateTimeFormat('ar-JO', { timeZone: AMMAN, dateStyle: 'short', timeStyle: 'medium' }).format(new Date(iso))
}
