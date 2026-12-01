import { useEffect, useState, type FormEvent } from 'react'
import { fetchMe, type Me } from '../auth/authApi'
import { createTodo, fetchTodos } from './api/todosApi'
import { TodoList } from './components/TodoList'
import type { Todo } from './types'

type LoadState =
  { status: 'loading' } | { status: 'error'; message: string } | { status: 'ready'; me: Me; todos: Todo[] }

/** Owns the data for the todos feature: loading, error and ready states, plus the create form. */
export function TodosPage() {
  const [state, setState] = useState<LoadState>({ status: 'loading' })
  const [title, setTitle] = useState('')

  useEffect(() => {
    Promise.all([fetchMe(), fetchTodos()])
      .then(([me, todos]) => setState({ status: 'ready', me, todos }))
      .catch(() => setState({ status: 'error', message: 'Kunde inte hämta uppgifterna. Körs API:t?' }))
  }, [])

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    if (title.trim() === '' || state.status !== 'ready') {
      return
    }
    const created = await createTodo(title)
    setState({ ...state, todos: [created, ...state.todos] })
    setTitle('')
  }

  return (
    <main>
      <h1>Uppgifter</h1>
      {/* Shown from the token, never chosen here */}
      {state.status === 'ready' && (
        <p>
          Team: {state.me.team} ({state.me.role})
        </p>
      )}
      <form onSubmit={handleSubmit}>
        <label htmlFor="title">Ny uppgift</label>
        <input id="title" value={title} onChange={(event) => setTitle(event.target.value)} />
        <button type="submit">Lägg till</button>
      </form>
      {state.status === 'loading' && <p>Laddar...</p>}
      {state.status === 'error' && <p role="alert">{state.message}</p>}
      {state.status === 'ready' && <TodoList todos={state.todos} />}
    </main>
  )
}
