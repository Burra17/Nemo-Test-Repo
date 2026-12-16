import { useState, type FormEvent } from 'react'
import { login } from './authApi'

type Props = {
  onLoggedIn: () => void
}

/** The same message for an unknown email and a wrong password, so the page can't be used to find accounts. */
const wrongCredentials = 'Fel e-post eller lösenord.'

export function LoginPage({ onLoggedIn }: Props) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      if (await login(email, password)) {
        onLoggedIn()
        return
      }
      setError(wrongCredentials)
    } catch {
      setError('Kunde inte logga in just nu. Körs API:t?')
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <main>
      <h1>Logga in på Starter</h1>
      <form onSubmit={handleSubmit}>
        <label htmlFor="email">E-post</label>
        <input
          id="email"
          type="email"
          autoComplete="username"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          required
        />
        <label htmlFor="password">Lösenord</label>
        <input
          id="password"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          required
        />
        <button type="submit" disabled={submitting}>
          {submitting ? 'Loggar in...' : 'Logga in'}
        </button>
      </form>
      {error && <p role="alert">{error}</p>}
    </main>
  )
}
