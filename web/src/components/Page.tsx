import type { ReactNode } from 'react'
import { Link } from 'react-router'

interface PageProps {
  title: string
  subtitle?: ReactNode
  /** Big welcome band with floating decorations (booking page); otherwise a small purple header. */
  hero?: boolean
  width?: 'narrow' | 'default' | 'wide'
  back?: { to: string; label: string }
  children: ReactNode
}

/**
 * Every page starts with a purple header that continues the top bar, followed by its content.
 * The decorations are in their own grid column, so they can never cover the heading text.
 */
export function Page({ title, subtitle, hero = false, width = 'default', back, children }: PageProps) {
  return (
    <>
      <div className={`page-header${hero ? ' page-header-hero' : ''}`}>
        <div className={`container container-${width} page-header-inner`}>
          <div className="page-header-text">
            {back && (
              <Link className="back-link" to={back.to}>
                <span aria-hidden="true">←</span> {back.label}
              </Link>
            )}
            <h1>{title}</h1>
            {subtitle && <p className="page-subtitle">{subtitle}</p>}
          </div>
          {hero && (
            <div className="hero-decor" aria-hidden="true">
              <span className="decor-ring" />
              <span className="decor-square" />
            </div>
          )}
        </div>
      </div>
      <div className={`container container-${width} page-body`}>{children}</div>
    </>
  )
}
