import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api } from '../api/endpoints'
import { setUnauthorizedHandler } from '../api/http'
import { clearSession, readSession, saveSession, type Session } from './session'
import { AuthContext, type AuthState } from './useAuth'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(readSession)
  const [ended, setEnded] = useState<AuthState['ended']>(null)

  const endSession = useCallback((reason: 'logout' | 'expired') => {
    clearSession()
    setSession(null)
    setEnded(reason)
  }, [])

  // The API answered 401 to a request with a token: it expired or the account was deactivated.
  useEffect(() => setUnauthorizedHandler(() => endSession('expired')), [endSession])

  // Log out when the token expires, even if no request is made.
  useEffect(() => {
    if (!session) return
    const timer = setTimeout(() => endSession('expired'), Math.max(Date.parse(session.expiresAt) - Date.now(), 0))
    return () => clearTimeout(timer)
  }, [session, endSession])

  const login = useCallback(async (email: string, password: string) => {
    const response = await api.login(email, password)
    const next: Session = { accessToken: response.accessToken, expiresAt: response.expiresAt, user: response.user }
    saveSession(next)
    setSession(next)
    setEnded(null)
    return response.user
  }, [])

  const logout = useCallback(() => endSession('logout'), [endSession])

  const value = useMemo<AuthState>(() => ({ session, ended, login, logout }), [session, ended, login, logout])
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
