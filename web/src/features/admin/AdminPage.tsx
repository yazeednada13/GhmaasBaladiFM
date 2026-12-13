import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../shared/api'
import type { Me } from '../../shared/types'
import { AuditTab, BranchesTab, MonitorTab } from './OperationsTabs'
import { BroadcastTab } from './BroadcastTab'
import { PlaylistsTab, TracksTab } from './LibraryTabs'
import { useAction, useLoad } from './hooks'
import { Button, ErrorText, Field } from './ui'

const TABS = [
  { id: 'broadcast', label: 'البث' },
  { id: 'playlists', label: 'قوائم التشغيل' },
  { id: 'tracks', label: 'المكتبة' },
  { id: 'monitor', label: 'المراقبة الحية' },
  { id: 'branches', label: 'الفروع' },
  { id: 'audit', label: 'السجل' },
] as const
type TabId = (typeof TABS)[number]['id']

export function AdminPage() {
  const me = useLoad<Me>('/api/v1/auth/me')
  const [tab, setTab] = useState<TabId>('broadcast')
  const [signingIn, setSigningIn] = useState(false)

  if (me.loading) return <Shell>…</Shell>
  if (signingIn && !me.data) {
    return (
      <Login
        onSignedIn={() => {
          setSigningIn(false)
          me.reload()
        }}
        onCancel={() => setSigningIn(false)}
      />
    )
  }

  // Anyone with the link can look around (read-only); changes need an admin sign-in.
  const canEdit = me.data?.canEdit ?? false
  return (
    <Shell
      user={
        <div className="flex items-center gap-3 text-sm">
          <span className="text-kofiyeh-cream/70">
            {me.data?.displayName}
            {!canEdit && <span className="ms-2 rounded bg-brass/20 px-1.5 py-0.5 text-xs text-brass">عرض فقط</span>}
          </span>
          {me.data ? (
            <Button onClick={() => void api('/api/v1/auth/logout', { method: 'POST' }).then(me.reload)}>خروج</Button>
          ) : (
            <Button onClick={() => setSigningIn(true)}>دخول المشرف</Button>
          )}
        </div>
      }
    >
      <nav className="flex flex-wrap gap-2" aria-label="أقسام الإدارة">
        {TABS.map((t) => (
          <button
            key={t.id}
            type="button"
            onClick={() => setTab(t.id)}
            aria-current={tab === t.id ? 'page' : undefined}
            className={`rounded-full px-4 py-1.5 text-sm transition ${tab === t.id ? 'bg-kofiyeh-cream text-thobe-black' : 'text-kofiyeh-cream/70 hover:text-kofiyeh-cream'}`}
          >
            {t.label}
          </button>
        ))}
      </nav>
      {tab === 'broadcast' && <BroadcastTab canEdit={canEdit} />}
      {tab === 'playlists' && <PlaylistsTab canEdit={canEdit} />}
      {tab === 'tracks' && <TracksTab canEdit={canEdit} />}
      {tab === 'monitor' && <MonitorTab />}
      {tab === 'branches' && <BranchesTab canEdit={canEdit} />}
      {tab === 'audit' && <AuditTab />}
    </Shell>
  )
}

function Shell({ children, user }: { children: React.ReactNode; user?: React.ReactNode }) {
  return (
    <main className="mx-auto min-h-dvh max-w-5xl space-y-6 p-4 sm:p-8">
      <header className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <Link to="/" className="text-sm tracking-widest text-brass">
            GHMAAS BALADI FM
          </Link>
          <h1 className="text-2xl font-bold text-kofiyeh-cream">غرفة التحكم</h1>
        </div>
        {user}
      </header>
      {children}
    </main>
  )
}

function Login({ onSignedIn, onCancel }: { onSignedIn: () => void; onCancel: () => void }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const action = useAction()

  async function submit(e: { preventDefault: () => void }) {
    e.preventDefault()
    const ok = await action.run(() => api('/api/v1/auth/login', { method: 'POST', json: { email, password } }))
    if (ok) onSignedIn()
  }

  return (
    <main className="grid min-h-dvh place-items-center p-8">
      <form onSubmit={(e) => void submit(e)} className="w-full max-w-sm space-y-4 text-start">
        <div className="space-y-2 text-center">
          <p className="text-sm tracking-widest text-brass">GHMAAS BALADI FM</p>
          <h1 className="text-3xl font-bold text-kofiyeh-cream">غرفة التحكم</h1>
        </div>
        <Field label="البريد الإلكتروني" type="email" autoComplete="username" required value={email} onChange={(e) => setEmail(e.target.value)} dir="ltr" />
        <Field label="كلمة المرور" type="password" autoComplete="current-password" required value={password} onChange={(e) => setPassword(e.target.value)} dir="ltr" />
        <ErrorText>{action.error && (action.error.includes('401') ? 'البريد أو كلمة المرور غلط' : action.error)}</ErrorText>
        <Button tone="primary" type="submit" disabled={action.busy} className="w-full py-2.5">
          دخول
        </Button>
        <Button onClick={onCancel} className="w-full">
          رجوع للعرض فقط
        </Button>
      </form>
    </main>
  )
}

