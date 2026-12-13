import { useState } from 'react'
import { api } from '../../shared/api'
import { formatAmmanTime, formatDateTime, formatDuration } from '../../shared/format'
import type { NowPlaying, OperatingWindow, PlaylistSummary, ProgramHistory } from '../../shared/types'
import { useAction, useLoad } from './hooks'
import { Button, Card, ErrorText, Muted, selectClass } from './ui'

const STATION = '/api/v1/stations/main'
const DAYS = ['الأحد', 'الإثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت']
const STATUS: Record<string, string> = { onAir: 'على الهوا', closed: 'خارج ساعات الدوام', paused: 'موقوف مؤقتاً', notStarted: 'لم يبدأ' }
const REASONS: Record<string, string> = { publish: 'نشر', skip: 'تخطي', resume: 'استئناف', hours: 'تعديل الدوام' }

export function BroadcastTab({ canEdit }: { canEdit: boolean }) {
  const now = useLoad<NowPlaying>(`${STATION}/now`, 5000)
  const playlists = useLoad<PlaylistSummary[]>('/api/v1/playlists')
  const history = useLoad<ProgramHistory[]>(`${STATION}/broadcast/history?take=10`)
  const [playlistId, setPlaylistId] = useState('')
  const action = useAction()

  const control = (verb: string, json?: unknown) =>
    void action
      .run(() => api(`${STATION}/broadcast/${verb}`, { method: 'POST', json: json ?? {} }))
      .then((ok) => {
        if (ok) {
          now.reload()
          history.reload()
        }
      })

  const n = now.data
  const selected = playlistId || playlists.data?.[0]?.id || ''
  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <Card title="على الهوا الآن">
        {n ? (
          <div className="space-y-3">
            <p className="text-sm">
              <span className={`me-2 inline-block size-2.5 rounded-full ${n.status === 'onAir' ? 'bg-flag-green' : 'bg-brass'}`} />
              {STATUS[n.status]}
            </p>
            {n.current ? (
              <div>
                <p className="text-xl font-bold text-kofiyeh-cream">{n.current.track.title}</p>
                <Muted>
                  {n.current.track.artist} · ينتهي {formatAmmanTime(n.current.endsAt)}
                </Muted>
              </div>
            ) : (
              n.nextOpening && <Muted>الافتتاح القادم: {formatAmmanTime(n.nextOpening, true)}</Muted>
            )}
            {n.segments.length > 1 && (
              <ol className="space-y-1 text-sm text-kofiyeh-cream/70">
                {n.segments.slice(1, 5).map((s) => (
                  <li key={`${s.programId}-${s.index}-${s.startsAt}`} className="flex justify-between gap-2">
                    <span>{s.track.title}</span>
                    <span dir="ltr">{formatAmmanTime(s.startsAt)}</span>
                  </li>
                ))}
              </ol>
            )}
            {canEdit && (
              <div className="flex flex-wrap gap-2 pt-2">
                <Button onClick={() => control('skip')} disabled={action.busy || n.status !== 'onAir'}>
                  تخطي الأغنية
                </Button>
                {n.status === 'paused' ? (
                  <Button tone="primary" onClick={() => control('resume')} disabled={action.busy}>
                    استئناف البث
                  </Button>
                ) : (
                  <Button tone="danger" onClick={() => control('pause')} disabled={action.busy || n.status === 'notStarted'}>
                    إيقاف مؤقت
                  </Button>
                )}
              </div>
            )}
          </div>
        ) : (
          <ErrorText>{now.error}</ErrorText>
        )}
      </Card>

      <Card title="نشر قائمة على الهوا">
        <Muted>القائمة الجديدة تبدأ عند انتهاء الأغنية الحالية، في كل الفروع بنفس اللحظة.</Muted>
        <div className="flex flex-wrap gap-2">
          <select className={`${selectClass} flex-1`} value={selected} onChange={(e) => setPlaylistId(e.target.value)} aria-label="القائمة">
            {playlists.data?.map((p) => (
              <option key={p.id} value={p.id}>
                {p.name} ({p.trackCount} · {formatDuration(p.totalDurationMs)})
              </option>
            ))}
          </select>
          <Button tone="primary" disabled={!canEdit || !selected || action.busy} onClick={() => control('publish', { playlistId: selected })}>
            انشر
          </Button>
        </div>
        <ErrorText>{action.error}</ErrorText>
      </Card>

      <HoursCard canEdit={canEdit} onSaved={now.reload} />

      <Card title="سجل البث">
        <ul className="space-y-2 text-sm">
          {history.data?.map((h) => (
            <li key={h.programId} className="flex justify-between gap-2 text-kofiyeh-cream/80">
              <span>
                #{h.sequence} · {REASONS[h.reason] ?? h.reason} · {h.trackCount} أغاني
              </span>
              <span dir="ltr" className="text-kofiyeh-cream/50">
                {formatDateTime(h.anchorUtc)}
              </span>
            </li>
          ))}
        </ul>
      </Card>
    </div>
  )
}

interface DayRow {
  open: boolean
  opens: string
  closes: string
}

function HoursCard({ canEdit, onSaved }: { canEdit: boolean; onSaved: () => void }) {
  const hours = useLoad<{ timeZoneId: string; windows: OperatingWindow[] }>(`${STATION}/broadcast/hours`)
  const [draft, setDraft] = useState<DayRow[] | null>(null)
  const action = useAction()

  const rows: DayRow[] =
    draft ??
    DAYS.map((_, day) => {
      const w = hours.data?.windows.find((x) => x.day === day)
      return { open: !!w, opens: w?.opens ?? '08:00', closes: w?.closes ?? '00:00' }
    })

  const update = (day: number, patch: Partial<DayRow>) => setDraft(rows.map((r, i) => (i === day ? { ...r, ...patch } : r)))

  async function save() {
    const windows = rows.flatMap((r, day) => (r.open ? [{ day, opens: r.opens, closes: r.closes }] : []))
    const ok = await action.run(() => api(`${STATION}/broadcast/hours`, { method: 'PUT', json: { windows } }))
    if (ok) {
      setDraft(null)
      hours.reload()
      onSaved()
    }
  }

  return (
    <Card title="ساعات الدوام (توقيت عمّان)">
      <Muted>00:00 كإغلاق تعني منتصف الليل. الإغلاق بعد منتصف الليل مسموح (مثلاً 10:00 ← 02:00).</Muted>
      <div className="space-y-2">
        {rows.map((row, day) => {
          const name = DAYS[day] ?? ''
          return (
            <div key={name} className="flex flex-wrap items-center gap-3 text-sm">
              <label className="flex w-28 items-center gap-2">
                <input type="checkbox" checked={row.open} disabled={!canEdit} onChange={(e) => update(day, { open: e.target.checked })} />
                {name}
              </label>
              <input type="time" aria-label={`${name} فتح`} className={selectClass} value={row.opens} disabled={!canEdit || !row.open} onChange={(e) => update(day, { opens: e.target.value })} />
              <span className="text-kofiyeh-cream/50">←</span>
              <input type="time" aria-label={`${name} إغلاق`} className={selectClass} value={row.closes} disabled={!canEdit || !row.open} onChange={(e) => update(day, { closes: e.target.value })} />
            </div>
          )
        })}
      </div>
      <ErrorText>{action.error}</ErrorText>
      {canEdit && (
        <Button tone="primary" disabled={!draft || action.busy} onClick={() => void save()}>
          حفظ الدوام
        </Button>
      )}
    </Card>
  )
}
