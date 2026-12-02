import { Link, NavLink, Outlet } from 'react-router'
import type { Role } from '../api/types'
import { useAuth } from '../auth/useAuth'

const roleNames: Record<Role, string> = { Admin: 'Yönetici', Staff: 'Personel', Customer: 'Müşteri' }

/** Menu items per role; visitors see the booking page and the login links. */
const menus: Record<Role | 'Anonymous', { to: string; label: string }[]> = {
  Anonymous: [{ to: '/', label: 'Randevu al' }],
  Customer: [
    { to: '/', label: 'Randevu al' },
    { to: '/appointments', label: 'Randevularım' },
  ],
  Staff: [
    { to: '/schedule', label: 'Randevularım' },
    { to: '/my-hours', label: 'Çalışma saatlerim' },
  ],
  Admin: [
    { to: '/schedule', label: 'Randevular' },
    { to: '/admin/services', label: 'Hizmetler' },
    { to: '/admin/staff', label: 'Personel' },
  ],
}

export function Layout() {
  const { session, logout } = useAuth()
  const user = session?.user

  return (
    <>
      <header className="header">
        <div className="container header-inner">
          <Link to="/" className="brand">
            Randevu
          </Link>
          <nav className="nav" aria-label="Ana menü">
            {menus[user?.role ?? 'Anonymous'].map((item) => (
              <NavLink key={item.to} to={item.to} end={item.to === '/'}>
                {item.label}
              </NavLink>
            ))}
            {user ? (
              <>
                <span className="nav-user">
                  {user.fullName}
                  {user.role !== 'Customer' && <span className="muted"> ({roleNames[user.role]})</span>}
                </span>
                <button type="button" className="link-button" onClick={logout}>
                  Çıkış
                </button>
              </>
            ) : (
              <>
                <NavLink to="/login">Giriş</NavLink>
                <NavLink to="/register">Kayıt ol</NavLink>
              </>
            )}
          </nav>
        </div>
      </header>
      <main className="container">
        <Outlet />
      </main>
    </>
  )
}
