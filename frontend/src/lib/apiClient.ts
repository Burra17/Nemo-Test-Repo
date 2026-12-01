import { session } from '../features/auth/session'

const apiUrl = import.meta.env.VITE_API_URL ?? 'http://localhost:5069'

/** Every call to the API goes through here, so the token is always sent the same way. */
export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  const headers = new Headers(init.headers)
  const token = session.get()
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }

  const response = await fetch(`${apiUrl}${path}`, { ...init, headers })

  // A 401 on a call that carried a token means the session is no longer valid (expired or tampered with).
  // A 401 without a token is the login form's "wrong email or password", and the form shows that itself.
  if (response.status === 401 && token) {
    session.clear()
    window.location.assign('/login')
  }
  return response
}

export async function readJson<T>(response: Response): Promise<T> {
  if (!response.ok) {
    throw new Error(`Request failed with status ${response.status}`)
  }
  return (await response.json()) as T
}
