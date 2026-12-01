import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { session } from '../features/auth/session'
import { apiFetch } from './apiClient'

describe('apiFetch', () => {
  const assign = vi.fn()

  beforeEach(() => {
    // jsdom can't navigate, so we watch where the app tries to go instead
    vi.spyOn(window, 'location', 'get').mockReturnValue({ ...window.location, assign })
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })))
  })

  afterEach(() => {
    session.clear()
    assign.mockReset()
    vi.restoreAllMocks()
    vi.unstubAllGlobals()
  })

  it('sends the token in the Authorization header', async () => {
    session.set('a-token')

    await apiFetch('/api/todos')

    const [, init] = vi.mocked(fetch).mock.calls[0]
    expect(new Headers(init?.headers).get('Authorization')).toBe('Bearer a-token')
  })

  it('sends you back to login and forgets the token when the API rejects it', async () => {
    session.set('an-expired-token')

    await apiFetch('/api/todos')

    expect(assign).toHaveBeenCalledWith('/login')
    expect(session.get()).toBeNull()
  })

  it('stays on the page for a 401 without a token, so the login form can show its message', async () => {
    await apiFetch('/api/auth/login', { method: 'POST' })

    expect(assign).not.toHaveBeenCalled()
  })
})
