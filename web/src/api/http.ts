import { readSession } from '../auth/session'

/** An HTTP error from the API, or a network failure (status 0). */
export class ApiError extends Error {
  readonly status: number
  readonly title?: string
  readonly detail?: string
  /** Seconds, from the Retry-After header (429 and 503). */
  readonly retryAfter?: number

  constructor(status: number, title?: string, detail?: string, retryAfter?: number) {
    super(title ?? `HTTP ${status}`)
    this.status = status
    this.title = title
    this.detail = detail
    this.retryAfter = retryAfter
  }
}

let onUnauthorized: () => void = () => {}

/** Called when a request that carried a token gets 401: the token expired or the user was deactivated. */
export function setUnauthorizedHandler(handler: () => void) {
  onUnauthorized = handler
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  body?: unknown
  signal?: AbortSignal
}

/**
 * Calls the API with the stored token. Paths are relative ("/api/..."): in development the Vite proxy
 * forwards them to the API, so no base URL is needed.
 */
export async function request<T>(path: string, { method = 'GET', body, signal }: RequestOptions = {}): Promise<T> {
  const token = readSession()?.accessToken
  const headers: Record<string, string> = { Accept: 'application/json' }
  if (token) headers.Authorization = `Bearer ${token}`
  if (body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal,
    })
  } catch (error) {
    if (signal?.aborted) throw error
    throw new ApiError(0)
  }

  if (response.ok) {
    return (response.status === 204 ? undefined : await response.json()) as T
  }

  if (response.status === 401 && token) onUnauthorized()

  // Errors are ProblemDetails ({ title, detail, ... }). The body may be empty, e.g. for 429.
  const problem: { title?: string; detail?: string } = await response.json().catch(() => ({}))
  const retryAfter = Number(response.headers.get('Retry-After')) || undefined
  throw new ApiError(response.status, problem.title, problem.detail, retryAfter)
}
