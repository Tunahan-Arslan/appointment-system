import { Link, NavLink, Outlet } from 'react-router'
import type { Role } from '../api/types'
import { useAuth } from '../auth/useAuth'

const roleNames: Record<Role, string> = { Admin: 'Yönetici', Staff: 'Personel', Customer: 'Müşteri' }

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
            <NavLink to="/" end>
              Randevu al
            </NavLink>
            {user?.role === 'Customer' && <NavLink to="/appointments">Randevularım</NavLink>}
            {user ? (
              <>
                <span className="nav-user" title={roleNames[user.role]}>
                  {user.fullName}
                </span>
                <button
                  type="button"
                  className="link-button"
                  onClick={logout}
                >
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
