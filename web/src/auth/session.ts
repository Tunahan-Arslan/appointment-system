import type { User } from '../api/types'

// The token is kept in sessionStorage (decision D-40): it survives a page reload but is removed when the
// tab or browser is closed. Any script on the page could read it, so the UI never renders HTML from data
// (React escapes text) and loads no third-party scripts.

const storageKey = 'appointment-system.session'

export interface Session {
  accessToken: string
  expiresAt: string
  user: User
}

export function readSession(): Session | null {
  const raw = sessionStorage.getItem(storageKey)
  if (!raw) return null
  try {
    const session = JSON.parse(raw) as Session
    if (Date.parse(session.expiresAt) > Date.now()) return session
  } catch {
    // Corrupt value: treat as logged out.
  }
  sessionStorage.removeItem(storageKey)
  return null
}

export function saveSession(session: Session) {
  sessionStorage.setItem(storageKey, JSON.stringify(session))
}

export function clearSession() {
  sessionStorage.removeItem(storageKey)
}
