import { createContext, useContext } from 'react'
import type { User } from '../api/types'
import type { Session } from './session'

export interface AuthState {
  session: Session | null
  /**
   * Why the last session ended: the user logged out, or the token expired / was rejected.
   * Protected pages use it to decide where to go (home page or login page).
   */
  ended: 'logout' | 'expired' | null
  login: (email: string, password: string) => Promise<User>
  logout: () => void
}

export const AuthContext = createContext<AuthState | null>(null)

export function useAuth(): AuthState {
  const auth = useContext(AuthContext)
  if (!auth) throw new Error('useAuth must be used inside <AuthProvider>.')
  return auth
}
