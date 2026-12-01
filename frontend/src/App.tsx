import { useState } from 'react'
import { LoginPage } from './features/auth/LoginPage'
import { session } from './features/auth/session'
import { TodosPage } from './features/todos/TodosPage'

export default function App() {
  // The token lives in memory, so after a reload (or a 401 sending us to /login) there is none: log in again.
  const [loggedIn, setLoggedIn] = useState(() => session.get() !== null)

  if (!loggedIn) {
    return (
      <LoginPage
        onLoggedIn={() => {
          window.history.replaceState(null, '', '/')
          setLoggedIn(true)
        }}
      />
    )
  }
  return <TodosPage />
}
