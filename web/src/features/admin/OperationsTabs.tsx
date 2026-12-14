import { useState } from 'react'
import { api } from '../../shared/api'
import { branchByCode } from '../../shared/branches'
import { formatDateTime } from '../../shared/format'
import type { AuditEntry, Branch, Dashboard } from '../../shared/types'
import { useAction, useLoad } from './hooks'
import { Button, Card, ErrorText, Field, Muted } from './ui'

const STATES: Record<string, string> = { playing: 'يشغّل', buffering: 'يحمّل', closed: 'مسكّر', paused: 'موقوف', connecting: 'يتصل', offline: 'بدون اتصال', notStarted: 'لم يبدأ' }

export function MonitorTab() {
  const dash = useLoad<Dashboard>('/api/v1/dashboard/live', 3000)
  const d = dash.data
  if (!d) return <ErrorText>{dash.error}</ErrorText>

  const stats: [string, string][] = [
    ['أجهزة متصلة', String(d.listenerCount)],
    ['متزامنة (< 250ms)', String(d.inSyncCount)],
    ['متوسط الانحراف', d.medianAbsDriftMs === null ? '—' : `${Math.round(d.medianAbsDriftMs)} ms`],
    ['فروع أونلاين', `${d.branches.filter((b) => b.isOnline).length} / ${d.branches.length}`],
  ]

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        {stats.map(([label, value]) => (
          <div key={label} className="rounded-2xl border border-kofiyeh-cream/10 p-4">
            <p className="text-xs text-kofiyeh-cream/60">{label}</p>
            <p dir="ltr" className="text-end text-2xl font-bold text-kofiyeh-cream">
              {value}
            </p>
          </div>
        ))}
      </div>
      <Card title="الأجهزة">
        {d.listeners.length === 0 ? (
          <Muted>ما في أجهزة متصلة. افتح /live على جهازين وشغّل الراديو.</Muted>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-start text-xs text-kofiyeh-cream/50">
                <tr>
                  <th className="py-1 text-start font-normal">الفرع</th>
                  <th className="text-start font-normal">الحالة</th>
                  <th className="text-start font-normal">الانحراف</th>
                  <th className="text-start font-normal">الجهاز</th>
                </tr>
              </thead>
              <tbody>
                {d.listeners.map((l) => (
                  <tr key={l.clientId} className="border-t border-kofiyeh-cream/5">
                    <td className="py-1.5">{l.branchName ?? l.branchCode ?? '—'}</td>
                    <td>{STATES[l.state] ?? l.state}</td>
                    <td dir="ltr" className={`text-end font-mono ${l.driftMs !== null && Math.abs(l.driftMs) < 250 ? 'text-flag-green' : 'text-brass'}`}>
                      {l.driftMs === null ? '—' : `${Math.round(l.driftMs)} ms`}
                    </td>
                    <td className="max-w-48 truncate text-kofiyeh-cream/50" title={l.device ?? ''}>
                      {shortDevice(l.device)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
    </div>
  )
}

function shortDevice(ua: string | null): string {
  if (!ua) return '—'
  const os = /iPhone|iPad|Android|Windows|Mac OS X|Linux/.exec(ua)?.[0] ?? ''
  const browser = /Edg|Chrome|Firefox|Safari/.exec(ua)?.[0] ?? ''
  return `${os} ${browser === 'Edg' ? 'Edge' : browser}`.trim() || ua.slice(0, 30)
}

interface BranchForm {
  name: string
  city: string
  code: string
  openingHours: string
  isActive: boolean
}

const EMPTY_FORM: BranchForm = { name: '', city: '', code: '', openingHours: '', isActive: true }

export function BranchesTab({ canEdit }: { canEdit: boolean }) {
  const branches = useLoad<Branch[]>('/api/v1/branches')
  const dash = useLoad<Dashboard>('/api/v1/dashboard/live', 5000)
  const [added, setAdded] = useState(0)
  const [editing, setEditing] = useState<string | null>(null)
  const action = useAction()

  const save = async (e: { preventDefault: () => void }, id: string | null, values: BranchForm) => {
    e.preventDefault()
    const json = { ...values, city: values.city || null, openingHours: values.openingHours || null }
    const ok = await action.run(() =>
      id ? api(`/api/v1/branches/${id}`, { method: 'PUT', json }) : api('/api/v1/branches', { method: 'POST', json }),
    )
    if (ok) {
      if (id) setEditing(null)
      else setAdded((n) => n + 1)
      branches.reload()
    }
  }

  const remove = (b: Branch) =>
    window.confirm(`حذف فرع ${b.name}؟`) && void action.run(() => api(`/api/v1/branches/${b.id}`, { method: 'DELETE' })).then(branches.reload)

  const online = (id: string) => dash.data?.branches.find((s) => s.id === id)

  return (
    <div className="space-y-6">
      <Card title="الفروع">
        <Muted>
          كل فرع إله رابط خاص بيفتحه مرة وحدة على جهاز الفرع. كل الفروع بتسمع نفس البث بنفس الثانية، والفرع اللي بيفتح متأخر بيدخل
          على اللي شغّال هلأ. سكّرة الفرع بتطفّي جهازه بس، والبث بيضل ماشي للباقي.
        </Muted>
        <ErrorText>{branches.error ?? action.error}</ErrorText>
        <ul className="grid gap-4 lg:grid-cols-2">
          {branches.data?.map((b) => {
            const link = `${window.location.origin}/live?branch=${encodeURIComponent(b.code)}`
            const info = branchByCode(b.code)
            const status = online(b.id)
            return (
              <li key={b.id} className={`rounded-2xl border p-4 ${b.isActive ? 'border-kofiyeh-cream/10' : 'border-dashed border-kofiyeh-cream/20 opacity-60'}`}>
                {editing === b.id ? (
                  <BranchEditor initial={{ name: b.name, city: b.city ?? '', code: b.code, openingHours: b.openingHours ?? '', isActive: b.isActive }} busy={action.busy} onCancel={() => setEditing(null)} onSave={(e, values) => void save(e, b.id, values)} />
                ) : (
                  <>
                    <div className="flex flex-wrap items-start justify-between gap-2">
                      <div>
                        <p className="text-lg text-kofiyeh-cream">فرع {b.name}</p>
                        <p className="text-sm text-kofiyeh-cream/60">{b.city ?? '—'}</p>
                      </div>
                      <div className="flex flex-wrap items-center gap-2 text-xs">
                        <span dir="ltr" className="rounded-full bg-kofiyeh-cream/10 px-2.5 py-1 font-mono">
                          {b.code}
                        </span>
                        <span className={`flex items-center gap-1.5 rounded-full px-2.5 py-1 ${status?.isOnline ? 'bg-flag-green/15 text-flag-green' : 'bg-kofiyeh-cream/5 text-kofiyeh-cream/50'}`}>
                          <span className={`size-1.5 rounded-full ${status?.isOnline ? 'bg-flag-green' : 'bg-kofiyeh-cream/30'}`} aria-hidden />
                          {status?.isOnline ? `أونلاين · ${String(status.devices)} ${status.devices === 1 ? 'جهاز' : 'أجهزة'}` : 'مش متصل'}
                        </span>
                        {!b.isActive && <span className="rounded-full bg-shemagh-red/20 px-2.5 py-1 text-shemagh-red">موقوف</span>}
                      </div>
                    </div>
                    <dl className="mt-3 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-sm">
                      <dt className="text-brass">الدوام</dt>
                      <dd className={b.openingHours ? 'text-kofiyeh-cream/80' : 'text-kofiyeh-cream/40'}>{b.openingHours ?? 'مش محدد، اكبس تعديل وحطّه'}</dd>
                      {info && (
                        <>
                          <dt className="text-brass">التقييم</dt>
                          <dd className="text-kofiyeh-cream/80">★ {info.rating.toFixed(1)}</dd>
                          <dt className="text-brass">بيميّزه</dt>
                          <dd className="text-kofiyeh-cream/80">{info.highlights.join('، ')}</dd>
                        </>
                      )}
                    </dl>
                    <p dir="ltr" className="mt-3 truncate rounded-lg bg-kofiyeh-cream/5 px-3 py-2 text-xs text-kofiyeh-cream/60">
                      {link}
                    </p>
                    <div className="mt-3 flex flex-wrap gap-2">
                      <Button onClick={() => void navigator.clipboard.writeText(link)}>نسخ الرابط</Button>
                      <a href={link} target="_blank" rel="noreferrer" className="rounded-full border border-kofiyeh-cream/20 px-4 py-1.5 text-sm text-kofiyeh-cream/80 hover:border-kofiyeh-cream/50">
                        افتح المشغّل
                      </a>
                      {canEdit && (
                        <>
                          <Button onClick={() => setEditing(b.id)}>تعديل</Button>
                          <Button tone="danger" onClick={() => remove(b)}>
                            حذف
                          </Button>
                        </>
                      )}
                    </div>
                  </>
                )}
              </li>
            )
          })}
        </ul>
      </Card>
      {canEdit && (
        <Card title="إضافة فرع">
          <BranchEditor key={added} initial={EMPTY_FORM} busy={action.busy} submitLabel="إضافة" onSave={(e, values) => void save(e, null, values)} />
        </Card>
      )}
    </div>
  )
}

interface BranchEditorProps {
  initial: BranchForm
  busy: boolean
  submitLabel?: string
  onSave: (e: { preventDefault: () => void }, values: BranchForm) => void
  onCancel?: () => void
}

function BranchEditor({ initial, busy, submitLabel = 'حفظ', onSave, onCancel }: BranchEditorProps) {
  const [values, setValues] = useState(initial)
  return (
    <form onSubmit={(e) => onSave(e, values)} className="grid gap-3 sm:grid-cols-2">
      <Field label="اسم الفرع" required maxLength={100} value={values.name} onChange={(e) => setValues({ ...values, name: e.target.value })} placeholder="طبربور" />
      <Field label="العنوان" maxLength={100} value={values.city} onChange={(e) => setValues({ ...values, city: e.target.value })} placeholder="عمّان · دوار الدبابة" />
      <Field label="الرمز (حروف إنجليزية وأرقام)" required dir="ltr" value={values.code} onChange={(e) => setValues({ ...values, code: e.target.value })} placeholder="TAB-02" />
      <Field label="ساعات الدوام" maxLength={60} value={values.openingHours} onChange={(e) => setValues({ ...values, openingHours: e.target.value })} placeholder="11 ص – 2/3 ص" />
      <label className="flex items-center gap-2 text-sm text-kofiyeh-cream/80 sm:col-span-2">
        <input type="checkbox" checked={values.isActive} onChange={(e) => setValues({ ...values, isActive: e.target.checked })} />
        الفرع شغّال (فرع موقوف ما بيظهر بالمراقبة)
      </label>
      <div className="flex gap-2 sm:col-span-2">
        <Button type="submit" tone="primary" disabled={busy}>
          {submitLabel}
        </Button>
        {onCancel && <Button onClick={onCancel}>إلغاء</Button>}
      </div>
    </form>
  )
}

export function AuditTab() {
  const audit = useLoad<AuditEntry[]>('/api/v1/dashboard/audit?take=100')
  return (
    <Card title="سجل العمليات">
      <ErrorText>{audit.error}</ErrorText>
      <ul className="divide-y divide-kofiyeh-cream/5 text-sm">
        {audit.data?.map((a, i) => (
          <li key={`${a.occurredAt}-${i}`} className="flex flex-wrap justify-between gap-2 py-2">
            <span>
              <span className="text-brass">{a.action}</span> <span className="text-kofiyeh-cream/80">{a.details}</span>
            </span>
            <span className="text-xs text-kofiyeh-cream/50">
              {a.actor} · <span dir="ltr">{formatDateTime(a.occurredAt)}</span>
            </span>
          </li>
        ))}
      </ul>
    </Card>
  )
}
