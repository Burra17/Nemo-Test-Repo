/**
 * The access token lives only in memory. It is gone after a reload, but a script smuggled into the page (XSS)
 * can't read it from localStorage, because it was never there.
 */
let accessToken: string | null = null

export const session = {
  get: () => accessToken,
  set: (token: string) => {
    accessToken = token
  },
  clear: () => {
    accessToken = null
  },
}
