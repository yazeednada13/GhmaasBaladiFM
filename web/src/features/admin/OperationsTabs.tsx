import { useState } from 'react'
import { api } from '../../shared/api'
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

export function BranchesTab({ canEdit }: { canEdit: boolean }) {
  const branches = useLoad<Branch[]>('/api/v1/branches')
  const [form, setForm] = useState({ name: '', city: '', code: '' })
  const action = useAction()

  async function create(e: { preventDefault: () => void }) {
    e.preventDefault()
    if (await action.run(() => api('/api/v1/branches', { method: 'POST', json: { ...form, city: form.city || null, isActive: true } }))) {
      setForm({ name: '', city: '', code: '' })
      branches.reload()
    }
  }

  const remove = (b: Branch) =>
    window.confirm(`حذف فرع ${b.name}؟`) && void action.run(() => api(`/api/v1/branches/${b.id}`, { method: 'DELETE' })).then(branches.reload)

  return (
    <div className="space-y-6">
      <Card title="الفروع">
        <Muted>كل فرع يفتح رابطه الخاص مرة وحدة على جهاز الفرع، وبعدها بنعرف مين متصل من المراقبة الحية.</Muted>
        <ul className="divide-y divide-kofiyeh-cream/5">
          {branches.data?.map((b) => {
            const link = `${window.location.origin}/live?branch=${encodeURIComponent(b.code)}`
            return (
              <li key={b.id} className="flex flex-wrap items-center gap-3 py-2 text-sm">
                <div className="flex-1">
                  <p className="text-kofiyeh-cream">
                    {b.name} <span className="text-kofiyeh-cream/50">· {b.city ?? '—'}</span>
                  </p>
                  <p dir="ltr" className="text-end text-xs text-kofiyeh-cream/50">
                    {link}
                  </p>
                </div>
                <Button onClick={() => void navigator.clipboard.writeText(link)}>نسخ الرابط</Button>
                {canEdit && (
                  <Button tone="danger" onClick={() => remove(b)}>
                    حذف
                  </Button>
                )}
              </li>
            )
          })}
        </ul>
      </Card>
      {canEdit && (
        <Card title="إضافة فرع">
          <form onSubmit={(e) => void create(e)} className="grid gap-3 sm:grid-cols-3">
            <Field label="الاسم" required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} />
            <Field label="المدينة" value={form.city} onChange={(e) => setForm({ ...form, city: e.target.value })} />
            <Field label="الرمز (حروف إنجليزية وأرقام)" required dir="ltr" value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} placeholder="AMM-01" />
            <div className="space-y-2 sm:col-span-3">
              <ErrorText>{action.error}</ErrorText>
              <Button type="submit" tone="primary" disabled={action.busy}>
                إضافة
              </Button>
            </div>
          </form>
        </Card>
      )}
    </div>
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
