import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import type { Role } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Empty } from './Status'

/**
 * Sends anonymous visitors to the login page and back here afterwards. After the user logs out
 * themselves, it goes to the home page instead.
 * This is only for convenience: the API checks the token and role on every request.
 */
export function RequireAuth({ role, children }: { role: Role; children: ReactNode }) {
  const { session, ended } = useAuth()
  const location = useLocation()

  if (!session) {
    if (ended === 'logout') return <Navigate to="/" replace />
    const next = encodeURIComponent(location.pathname + location.search)
    return <Navigate to={`/login?next=${next}`} replace />
  }
  if (session.user.role !== role) {
    return <Empty>Bu sayfa yalnızca müşteri hesapları içindir.</Empty>
  }
  return children
}
