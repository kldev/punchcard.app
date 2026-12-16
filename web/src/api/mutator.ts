/**
 * One problem of a refusal, as the API sends it (db/errors.md): the number decides the status (51000-51299 400,
 * 513xx 403, 514xx 404, 519xx 409), the pointer names the field (#/name, #/cells/3/hours), the detail is for people.
 */
export interface ApiProblem {
  number: number
  pointer?: string | null
  detail: string
}

/**
 * A refused or failed call: the HTTP status, the problems of a refusal (`problems`), and the errors of the built-in
 * validation by field (`errors`, e.g. { Username: ["The Username field is required."] }).
 */
export class ApiError extends Error {
  readonly status: number
  readonly problems: ApiProblem[]
  readonly errors: Record<string, string[]>

  constructor(status: number, message: string, problems: ApiProblem[], errors: Record<string, string[]>) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problems = problems
    this.errors = errors
  }

  /** The first problem's number, e.g. 51021. */
  get number() {
    return this.problems[0]?.number
  }

  /** Problems for one field, by its pointer ("#/name"). */
  forPointer(pointer: string) {
    return this.problems.filter((p) => p.pointer === pointer)
  }
}

/** Called when the session is gone (401): the app shows the sign-in screen. */
let onSignedOut: (() => void) | undefined
export const setSignedOutHandler = (handler: () => void) => {
  onSignedOut = handler
}

interface ProblemBody {
  title?: string
  detail?: string
  problems?: ApiProblem[]
  errors?: Record<string, string[]>
}

/**
 * Every generated call goes through here: same origin (Vite passes /api to the API in development, the API serves
 * the page in production), the session cookie, JSON bodies. A non-2xx answer becomes ApiError.
 */
export async function apiFetch<T>(url: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(url, { ...init, credentials: 'same-origin' })
  if (response.ok) {
    if (response.status === 204) return undefined as T
    const type = response.headers.get('content-type') ?? ''
    if (type.includes('json')) return (await response.json()) as T
    if (type.startsWith('text/')) return (await response.text()) as T
    return (await response.blob()) as T
  }

  let body: ProblemBody = {}
  try {
    body = (await response.json()) as ProblemBody
  } catch {
    // not problem+json (a proxy error page, an empty body): the status says enough
  }
  const problems = Array.isArray(body.problems) ? body.problems : []
  const errors = body.errors && typeof body.errors === 'object' ? body.errors : {}
  const message =
    problems[0]?.detail ?? Object.values(errors)[0]?.[0] ?? body.detail ?? body.title ?? `The server answered ${response.status}.`

  // a session that ended while the page was open; a failed sign-in is a 401 too, but it is no signing out
  if (response.status === 401 && !url.startsWith('/api/auth/sign-in')) onSignedOut?.()
  throw new ApiError(response.status, message, problems, errors)
}
