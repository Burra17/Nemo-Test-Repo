import { apiFetch, readJson } from '../../../lib/apiClient'
import type { Todo } from '../types'

// No team in here: the API reads it from the token, not from anything the browser claims.

export async function fetchTodos(): Promise<Todo[]> {
  return readJson<Todo[]>(await apiFetch('/api/todos'))
}

export async function createTodo(title: string): Promise<Todo> {
  const response = await apiFetch('/api/todos', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ title }),
  })
  return readJson<Todo>(response)
}
