import { apiFetch, readJson } from '../../lib/apiClient'
import { session } from './session'

/** Mirrors MeResponse in the .NET API: who the token says you are. */
export type Me = {
  userId: string
  role: string
  team: string
}

type LoginResponse = { accessToken: string; expiresAt: string }

/** Returns false for wrong email or password. The API doesn't say which one, and neither do we. */
export async function login(email: string, password: string): Promise<boolean> {
  const response = await apiFetch('/api/auth/login', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  })
  if (response.status === 401) {
    return false
  }

  const { accessToken } = await readJson<LoginResponse>(response)
  session.set(accessToken)
  return true
}

export async function fetchMe(): Promise<Me> {
  return readJson<Me>(await apiFetch('/api/auth/me'))
}
