import { lazy, Suspense } from 'react'
import { BrowserRouter, Link, Route, Routes } from 'react-router'

const LivePage = lazy(() => import('../features/player/LivePage').then((m) => ({ default: m.LivePage })))
const AdminPage = lazy(() => import('../features/admin/AdminPage').then((m) => ({ default: m.AdminPage })))

export function App() {
  return (
    <BrowserRouter>
      <Suspense fallback={null}>
        <Routes>
          <Route path="/" element={<Home />} />
          <Route path="/live" element={<LivePage />} />
          <Route path="/admin" element={<AdminPage />} />
          <Route path="*" element={<Home />} />
        </Routes>
      </Suspense>
    </BrowserRouter>
  )
}

function Home() {
  return (
    <main className="grain grid min-h-dvh place-items-center p-8 text-center">
      <div className="space-y-4">
        <p className="text-sm tracking-widest text-brass">GHMAAS BALADI FM</p>
        <h1 className="font-display text-4xl font-bold text-kofiyeh-cream sm:text-6xl">غماس بلدي FM</h1>
        <p className="text-lg text-petra-rose">كل الفروع على نفس النغمة</p>
        <p className="pt-4">
          <Link to="/live" className="text-sm text-kofiyeh-cream/70 underline underline-offset-4 hover:text-kofiyeh-cream">
            شغّل الراديو
          </Link>
        </p>
      </div>
    </main>
  )
}
