import { useState } from 'react'
import { api } from '../../shared/api'
import { formatDuration } from '../../shared/format'
import type { Paged, Playlist, PlaylistItem, PlaylistSummary, Track } from '../../shared/types'
import { useAction, useLoad } from './hooks'
import { Button, Card, ErrorText, Field, Muted, selectClass } from './ui'

export function PlaylistsTab({ canEdit }: { canEdit: boolean }) {
  const list = useLoad<PlaylistSummary[]>('/api/v1/playlists')
  const [selected, setSelected] = useState<string | null>(null)
  const [name, setName] = useState('')
  const action = useAction()

  async function create(e: { preventDefault: () => void }) {
    e.preventDefault()
    let id = ''
    const ok = await action.run(async () => {
      id = (await api<Playlist>('/api/v1/playlists', { method: 'POST', json: { name } })).id
    })
    if (ok) {
      setName('')
      list.reload()
      setSelected(id)
    }
  }

  const current = selected ?? list.data?.[0]?.id ?? null
  return (
    <div className="grid gap-6 lg:grid-cols-[18rem_1fr]">
      <Card title="القوائم">
        <ul className="space-y-1">
          {list.data?.map((p) => (
            <li key={p.id}>
              <button
                type="button"
                onClick={() => setSelected(p.id)}
                className={`w-full rounded-lg px-3 py-2 text-start text-sm ${current === p.id ? 'bg-kofiyeh-cream/10 text-kofiyeh-cream' : 'text-kofiyeh-cream/70 hover:bg-kofiyeh-cream/5'}`}
              >
                <span className="block">{p.name}</span>
                <span className="text-xs text-kofiyeh-cream/50">
                  {p.trackCount} أغاني · {formatDuration(p.totalDurationMs)}
                </span>
              </button>
            </li>
          ))}
        </ul>
        {canEdit && (
          <form onSubmit={(e) => void create(e)} className="space-y-2">
            <Field label="قائمة جديدة" value={name} onChange={(e) => setName(e.target.value)} required maxLength={100} />
            <ErrorText>{action.error}</ErrorText>
            <Button type="submit" tone="primary" disabled={action.busy}>
              إنشاء
            </Button>
          </form>
        )}
      </Card>
      {current && (
        <PlaylistEditor
          key={current}
          id={current}
          canEdit={canEdit}
          onChanged={list.reload}
          onDeleted={() => {
            setSelected(null)
            list.reload()
          }}
        />
      )}
    </div>
  )
}

function PlaylistEditor({ id, canEdit, onChanged, onDeleted }: { id: string; canEdit: boolean; onChanged: () => void; onDeleted: () => void }) {
  const playlist = useLoad<Playlist>(`/api/v1/playlists/${id}`)
  const library = useLoad<Paged<Track>>('/api/v1/tracks?status=active&pageSize=100')
  const [items, setItems] = useState<PlaylistItem[] | null>(null)
  const [toAdd, setToAdd] = useState('')
  const [dragging, setDragging] = useState<number | null>(null)
  const action = useAction()

  const p = playlist.data
  if (!p) return <ErrorText>{playlist.error}</ErrorText>
  const current = items ?? p.items
  const { version, name } = p
  const dirty = items !== null

  const move = (from: number, to: number) => {
    if (to < 0 || to >= current.length) return
    const next = [...current]
    const [item] = next.splice(from, 1)
    if (!item) return
    next.splice(to, 0, item)
    setItems(next)
  }

  const add = () => {
    const track = library.data?.items.find((t) => t.id === (toAdd || library.data?.items[0]?.id))
    if (!track) return
    setItems([...current, { position: current.length, trackId: track.id, title: track.title, artist: track.artist, durationMs: track.durationMs, isActive: true }])
  }

  async function save() {
    const ok = await action.run(() =>
      api(`/api/v1/playlists/${id}/items`, { method: 'PUT', json: { trackIds: current.map((i) => i.trackId), version } }),
    )
    if (ok) {
      setItems(null)
      playlist.reload()
      onChanged()
    }
  }

  async function remove() {
    if (!window.confirm(`حذف القائمة "${name}"؟`)) return
    if (await action.run(() => api(`/api/v1/playlists/${id}`, { method: 'DELETE' }))) onDeleted()
  }

  const total = current.reduce((sum, i) => sum + i.durationMs, 0)
  const conflict = action.error && action.error.includes('Someone else')
  return (
    <Card
      title={p.name}
      actions={
        canEdit && (
          <div className="flex gap-2">
            <Button tone="primary" disabled={!dirty || action.busy} onClick={() => void save()}>
              حفظ الترتيب
            </Button>
            {dirty && <Button onClick={() => setItems(null)}>تراجع</Button>}
            <Button tone="danger" onClick={() => void remove()}>
              حذف
            </Button>
          </div>
        )
      }
    >
      <Muted>
        {current.length} أغاني · {formatDuration(total)} · {canEdit && 'اسحب الأغاني لترتيبها. '}التعديل لا يؤثر على البث حتى تنشر القائمة من تبويب البث.
      </Muted>
      <ErrorText>{conflict ? 'حدا ثاني عدّل القائمة بنفس الوقت. اضغط تراجع وعدّل من جديد.' : action.error}</ErrorText>
      <ol className="space-y-1">
        {current.map((item, index) => (
          <li
            key={`${item.trackId}-${index}`}
            draggable={canEdit}
            onDragStart={(e) => {
              e.dataTransfer.effectAllowed = 'move'
              setDragging(index)
            }}
            onDragOver={(e) => {
              if (dragging === null) return
              e.preventDefault()
              if (dragging !== index) {
                move(dragging, index)
                setDragging(index)
              }
            }}
            onDragEnd={() => setDragging(null)}
            className={`flex items-center gap-2 rounded-lg px-2 py-1.5 text-sm transition-colors hover:bg-kofiyeh-cream/5 ${canEdit ? 'cursor-grab active:cursor-grabbing' : ''} ${dragging === index ? 'bg-shemagh-red/15 ring-1 ring-shemagh-red/50' : ''}`}
          >
            {canEdit && (
              <span className="select-none text-kofiyeh-cream/30" aria-hidden title="اسحب لترتيب الأغاني">
                ⋮⋮
              </span>
            )}
            <span className="w-6 text-kofiyeh-cream/40">{index + 1}</span>
            <span className={`flex-1 ${item.isActive ? 'text-kofiyeh-cream' : 'text-shemagh-red line-through'}`}>{item.title}</span>
            <span dir="ltr" className="text-kofiyeh-cream/50">
              {formatDuration(item.durationMs)}
            </span>
            {canEdit && (
              <span className="flex gap-1">
                <Button aria-label="لفوق" onClick={() => move(index, index - 1)} disabled={index === 0}>
                  ↑
                </Button>
                <Button aria-label="لتحت" onClick={() => move(index, index + 1)} disabled={index === current.length - 1}>
                  ↓
                </Button>
                <Button aria-label="شيل" tone="danger" onClick={() => setItems(current.filter((_, i) => i !== index))}>
                  ✕
                </Button>
              </span>
            )}
          </li>
        ))}
      </ol>
      {canEdit && (
        <div className="flex flex-wrap gap-2 border-t border-kofiyeh-cream/10 pt-4">
          <select className={`${selectClass} flex-1`} value={toAdd} onChange={(e) => setToAdd(e.target.value)} aria-label="أغنية للإضافة">
            {library.data?.items.map((t) => (
              <option key={t.id} value={t.id}>
                {t.title} ({formatDuration(t.durationMs)})
              </option>
            ))}
          </select>
          <Button onClick={add}>إضافة للقائمة</Button>
        </div>
      )}
    </Card>
  )
}

export function TracksTab({ canEdit }: { canEdit: boolean }) {
  const [status, setStatus] = useState('active')
  const tracks = useLoad<Paged<Track>>(`/api/v1/tracks?status=${status}&pageSize=100`)
  const action = useAction()

  const [editing, setEditing] = useState<string | null>(null)
  const archive = (t: Track) =>
    void action.run(() => api(`/api/v1/tracks/${t.id}/${t.status === 'active' ? 'archive' : 'restore'}`, { method: 'POST' })).then(tracks.reload)

  return (
    <div className="space-y-6">
      {canEdit && <UploadCard onUploaded={tracks.reload} />}
      <Card
        title="المكتبة"
        actions={
          <select className={selectClass} value={status} onChange={(e) => setStatus(e.target.value)} aria-label="الحالة">
            <option value="active">فعّالة</option>
            <option value="archived">مؤرشفة</option>
          </select>
        }
      >
        <ErrorText>{action.error ?? tracks.error}</ErrorText>
        <ul className="divide-y divide-kofiyeh-cream/5">
          {tracks.data?.items.map((t) => (
            <li key={t.id} className="flex flex-wrap items-center gap-3 py-2 text-sm">
              <div className="flex-1">
                <p className="text-kofiyeh-cream">{t.title}</p>
                <p className="text-xs text-kofiyeh-cream/50">
                  {t.artist ?? '—'} · {t.licenseSource}
                </p>
              </div>
              <audio controls preload="none" src={t.audioUrl} className="h-8 max-w-48" />
              <span dir="ltr" className="text-kofiyeh-cream/50">
                {formatDuration(t.durationMs)}
              </span>
              {canEdit && <Button onClick={() => setEditing(editing === t.id ? null : t.id)}>تعديل</Button>}
              {canEdit && <Button onClick={() => archive(t)}>{t.status === 'active' ? 'أرشفة' : 'استرجاع'}</Button>}
              {editing === t.id && (
                <EditTrackForm
                  track={t}
                  onDone={() => {
                    setEditing(null)
                    tracks.reload()
                  }}
                />
              )}
            </li>
          ))}
        </ul>
        {tracks.data && tracks.data.items.length === 0 && <Muted>ما في أغاني هون.</Muted>}
      </Card>
    </div>
  )
}

function EditTrackForm({ track, onDone }: { track: Track; onDone: () => void }) {
  const [title, setTitle] = useState(track.title)
  const [artist, setArtist] = useState(track.artist ?? '')
  const [license, setLicense] = useState(track.licenseSource)
  const [licenseUrl, setLicenseUrl] = useState(track.licenseUrl ?? '')
  const action = useAction()

  async function submit(e: { preventDefault: () => void }) {
    e.preventDefault()
    const ok = await action.run(() =>
      api(`/api/v1/tracks/${track.id}`, {
        method: 'PUT',
        json: { title, artist: artist || null, licenseSource: license, licenseUrl: licenseUrl || null },
      }),
    )
    if (ok) onDone()
  }

  return (
    <form onSubmit={(e) => void submit(e)} className="grid w-full gap-3 rounded-xl bg-kofiyeh-cream/[0.03] p-4 sm:grid-cols-2">
      <Field label="العنوان" value={title} onChange={(e) => setTitle(e.target.value)} required maxLength={200} />
      <Field label="الفنان" value={artist} onChange={(e) => setArtist(e.target.value)} maxLength={200} />
      <Field label="مصدر الترخيص" value={license} onChange={(e) => setLicense(e.target.value)} required maxLength={200} />
      <Field label="رابط الترخيص (اختياري)" type="url" dir="ltr" value={licenseUrl} onChange={(e) => setLicenseUrl(e.target.value)} maxLength={500} />
      <div className="flex flex-wrap items-center gap-2 sm:col-span-2">
        <Button type="submit" tone="primary" disabled={action.busy}>
          حفظ
        </Button>
        <Button onClick={onDone}>إلغاء</Button>
        <ErrorText>{action.error}</ErrorText>
      </div>
    </form>
  )
}

function UploadCard({ onUploaded }: { onUploaded: () => void }) {
  const [file, setFile] = useState<File | null>(null)
  const [title, setTitle] = useState('')
  const [artist, setArtist] = useState('')
  const [license, setLicense] = useState('')
  const [formKey, setFormKey] = useState(0)
  const action = useAction()

  async function submit(e: { preventDefault: () => void }) {
    e.preventDefault()
    if (!file) return
    const form = new FormData()
    form.append('file', file)
    if (title) form.append('title', title)
    if (artist) form.append('artist', artist)
    form.append('licenseSource', license)
    const ok = await action.run(() => api('/api/v1/tracks', { method: 'POST', body: form }))
    if (ok) {
      setFile(null)
      setTitle('')
      setArtist('')
      setFormKey((k) => k + 1)
      onUploaded()
    }
  }

  return (
    <Card title="رفع أغنية">
      <form key={formKey} onSubmit={(e) => void submit(e)} className="grid gap-3 sm:grid-cols-2">
        <label className="grid gap-1 text-sm sm:col-span-2">
          <span className="text-kofiyeh-cream/70">ملف الصوت (MP3 أو AAC أو M4A، حتى 25 MB)</span>
          <input type="file" accept="audio/mpeg,audio/mp4,audio/aac,.mp3,.m4a,.aac" required onChange={(e) => setFile(e.target.files?.[0] ?? null)} />
        </label>
        <Field label="العنوان (اختياري، يُقرأ من الملف)" value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} />
        <Field label="الفنان (اختياري)" value={artist} onChange={(e) => setArtist(e.target.value)} maxLength={200} />
        <div className="sm:col-span-2">
          <Field label="مصدر الترخيص (إلزامي)" value={license} onChange={(e) => setLicense(e.target.value)} required maxLength={200} placeholder="مثال: مرخّصة للبث التجاري من …" />
        </div>
        <div className="space-y-2 sm:col-span-2">
          <ErrorText>{action.error}</ErrorText>
          <Button type="submit" tone="primary" disabled={action.busy || !file}>
            {action.busy ? 'عم نرفع…' : 'رفع'}
          </Button>
        </div>
      </form>
    </Card>
  )
}

