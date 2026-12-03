import { useRef, useState, type KeyboardEvent } from 'react'
import { Link, NavLink, Outlet, useLocation } from 'react-router'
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
  const { pathname } = useLocation()
  const toggleRef = useRef<HTMLButtonElement>(null)

  // Narrow screens only (the toggle is hidden from 720px up): the menu is a disclosure panel.
  // It remembers the page it was opened on, so any navigation closes it without an effect.
  const [openOn, setOpenOn] = useState<string | null>(null)
  const menuOpen = openOn === pathname
  const closeMenu = () => setOpenOn(null)

  const closeOnEscape = (event: KeyboardEvent) => {
    if (event.key === 'Escape' && menuOpen) {
      closeMenu()
      toggleRef.current?.focus()
    }
  }

  return (
    <>
      <a className="skip-link" href="#main">
        İçeriğe geç
      </a>
      <header className="topbar" onKeyDown={closeOnEscape}>
        <div className="container container-wide topbar-inner">
          <Link to="/" className="brand">
            <span className="brand-mark" aria-hidden="true" />
            Randevu
          </Link>
          <button
            ref={toggleRef}
            type="button"
            className="nav-toggle"
            aria-expanded={menuOpen}
            aria-controls="main-menu"
            onClick={() => setOpenOn(menuOpen ? null : pathname)}
          >
            <span className="nav-toggle-icon" aria-hidden="true">
              <span />
              <span />
              <span />
            </span>
            Menü
          </button>
          <nav id="main-menu" className={menuOpen ? 'nav nav-open' : 'nav'} aria-label="Ana menü">
            {menus[user?.role ?? 'Anonymous'].map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className="nav-link"
                onClick={closeMenu}
              >
                {item.label}
              </NavLink>
            ))}
            {user ? (
              <>
                <span className="nav-user">
                  {user.fullName}
                  {user.role !== 'Customer' && <span className="nav-role"> · {roleNames[user.role]}</span>}
                </span>
                <button
                  type="button"
                  className="nav-link nav-button"
                  onClick={() => {
                    closeMenu()
                    logout()
                  }}
                >
                  Çıkış
                </button>
              </>
            ) : (
              <>
                <NavLink to="/login" className="nav-link" onClick={closeMenu}>
                  Giriş
                </NavLink>
                <NavLink to="/register" className="nav-link nav-link-accent" onClick={closeMenu}>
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
