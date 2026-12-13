import { useCallback, useEffect, useState } from 'react'
import { api, ApiError, errorText } from '../../shared/api'

/** Loads JSON from the API; `reload` refetches. `path = null` skips loading. */
// eslint-disable-next-line @typescript-eslint/no-unnecessary-type-parameters -- T types the loaded JSON
export function useLoad<T>(path: string | null, refreshMs?: number) {
  const [state, setState] = useState<{ data?: T; error?: string; loading: boolean }>({ loading: true })
  const [tick, setTick] = useState(0)
  const reload = useCallback(() => setTick((t) => t + 1), [])

  useEffect(() => {
    if (!path) return
    let alive = true
    api<T>(path)
      .then((data) => alive && setState({ data, loading: false }))
      .catch((e: unknown) =>
        // Signed out: drop stale data. Other errors keep the last good data on screen.
        alive && setState((s) => (e instanceof ApiError && e.status === 401 ? { error: errorText(e), loading: false } : { ...s, error: errorText(e), loading: false })),
      )
    return () => {
      alive = false
    }
  }, [path, tick])

  useEffect(() => {
    if (!refreshMs) return
    const id = window.setInterval(reload, refreshMs)
    return () => window.clearInterval(id)
  }, [refreshMs, reload])

  return { ...state, reload }
}

/** Runs an action, tracking busy state and turning API errors into a message. */
export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const run = useCallback(async (action: () => Promise<unknown>) => {
    setBusy(true)
    setError(null)
    try {
      await action()
      return true
    } catch (e) {
      setError(errorText(e))
      return false
    } finally {
      setBusy(false)
    }
  }, [])
  return { busy, error, run, clearError: () => setError(null) }
}
