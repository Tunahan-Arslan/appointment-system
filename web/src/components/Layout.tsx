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
      <a className="skip-link" href="#main">
        İçeriğe geç
      </a>
      <header className="topbar">
        <div className="container container-wide topbar-inner">
          <Link to="/" className="brand">
            <span className="brand-mark" aria-hidden="true" />
            Randevu
          </Link>
          <nav className="nav" aria-label="Ana menü">
            {menus[user?.role ?? 'Anonymous'].map((item) => (
              <NavLink key={item.to} to={item.to} end={item.to === '/'} className="nav-link">
                {item.label}
              </NavLink>
            ))}
            {user ? (
              <>
                <span className="nav-user">
                  {user.fullName}
                  {user.role !== 'Customer' && <span className="nav-role"> · {roleNames[user.role]}</span>}
                </span>
                <button type="button" className="nav-link nav-button" onClick={logout}>
                  Çıkış
                </button>
              </>
            ) : (
              <>
                <NavLink to="/login" className="nav-link">
                  Giriş
                </NavLink>
                <NavLink to="/register" className="nav-link nav-link-accent">
                  Kayıt ol
                </NavLink>
              </>
            )}
          </nav>
        </div>
      </header>
      <main id="main" tabIndex={-1}>
        <Outlet />
      </main>
    </>
  )
}
