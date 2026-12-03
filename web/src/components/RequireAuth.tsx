import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import type { Role } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Empty } from './Status'
import { Page } from './Page'

/**
 * Sends anonymous visitors to the login page and back here afterwards. After the user logs out
 * themselves, it goes to the home page instead.
 * This is only for convenience: the API checks the token and role on every request.
 */
export function RequireAuth({ roles, children }: { roles: Role[]; children: ReactNode }) {
  const { session, ended } = useAuth()
  const location = useLocation()

  if (!session) {
    if (ended === 'logout') return <Navigate to="/" replace />
    const next = encodeURIComponent(location.pathname + location.search)
    return <Navigate to={`/login?next=${next}`} replace />
  }
  if (!roles.includes(session.user.role)) {
    return (
      <Page title="Erişim yok" width="narrow">
        <Empty>Bu sayfaya erişim yetkiniz yok.</Empty>
      </Page>
    )
  }
  return children
}
