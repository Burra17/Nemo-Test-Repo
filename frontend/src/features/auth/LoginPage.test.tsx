import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { LoginPage } from './LoginPage'

describe('LoginPage', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('shows one message for a wrong password that does not reveal which field was wrong', async () => {
    // Arrange: API:t svarar 401, precis som vid fel lösenord
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(null, { status: 401 })))
    const onLoggedIn = vi.fn()
    const user = userEvent.setup()
    render(<LoginPage onLoggedIn={onLoggedIn} />)

    // Act
    await user.type(screen.getByLabelText(/e-post/i), 'anna@salj.test')
    await user.type(screen.getByLabelText(/lösenord/i), 'fel-lösenord-123')
    await user.click(screen.getByRole('button', { name: /logga in/i }))

    // Assert: samma meddelande oavsett vilket fält som var fel, och ingen inloggning
    expect(await screen.findByRole('alert')).toHaveTextContent(/fel e-post eller lösenord/i)
    expect(onLoggedIn).not.toHaveBeenCalled()
  })
})
