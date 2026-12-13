/** Thin fetch wrapper: same-origin cookies, the CSRF header the API requires, and RFC 9457 errors as exceptions. */
export class ApiError extends Error {
  readonly status: number
  readonly fields: Record<string, string[]> | undefined

  constructor(status: number, message: string, fields?: Record<string, string[]>) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

type Init = Omit<RequestInit, 'body'> & { json?: unknown; body?: BodyInit }

export async function api<T>(path: string, init: Init = {}): Promise<T> {
  const { json, ...rest } = init
  const headers = new Headers(rest.headers)
  headers.set('X-Requested-With', 'ghmaas')
  let body = rest.body
  if (json !== undefined) {
    headers.set('Content-Type', 'application/json')
    body = JSON.stringify(json)
  }

  const response = await fetch(path, { ...rest, headers, body: body ?? null, credentials: 'same-origin' })
  if (!response.ok) {
    let problem: { title?: string; errors?: Record<string, string[]> } = {}
    try {
      problem = (await response.json()) as typeof problem
    } catch {
      // not JSON
    }
    throw new ApiError(response.status, problem.title ?? `HTTP ${response.status}`, problem.errors)
  }

  return response.status === 204 ? (undefined as T) : ((await response.json()) as T)
}

export function errorText(error: unknown): string {
  if (error instanceof ApiError && error.fields) {
    return Object.values(error.fields).flat().join(' · ') || error.message
  }
  return error instanceof Error ? error.message : String(error)
}
