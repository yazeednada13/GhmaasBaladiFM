/**
 * Phase 0 shell: proves the SPA is built and served by the API.
 * Routing, the player, the admin console and the landing experience arrive in later phases.
 */
export function App() {
  return (
    <main className="grid min-h-dvh place-items-center p-8 text-center">
      <div className="space-y-4">
        <p className="text-sm tracking-widest text-brass">GHMAAS BALADI FM</p>
        <h1 className="text-4xl font-bold text-kofiyeh-cream sm:text-6xl">غماس بلدي FM</h1>
        <p className="text-lg text-petra-rose">كل الفروع على نفس النغمة… قريباً</p>
      </div>
    </main>
  )
}
