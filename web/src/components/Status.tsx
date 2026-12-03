import type { CSSProperties, ReactNode } from 'react'
import { errorMessage } from '../api/messages'

/**
 * Skeleton placeholders in the shape of what is loading. Screen readers hear the text instead.
 * "cards" for lists, "slots" for the time grid, "lines" for small blocks inside a card.
 */
export function Loading({
  text = 'Yükleniyor…',
  kind = 'cards',
  count,
}: {
  text?: string
  kind?: 'cards' | 'slots' | 'lines'
  count?: number
}) {
  const n = count ?? (kind === 'slots' ? 12 : 3)
  return (
    <div className={`skeleton-group skeleton-group-${kind}`} role="status">
      <span className="visually-hidden">{text}</span>
      {Array.from({ length: n }, (_, i) => (
        <div key={i} className={`skeleton skeleton-${kind}`} aria-hidden="true" />
      ))}
    </div>
  )
}

export function ErrorBox({ error, onRetry }: { error: unknown; onRetry?: () => void }) {
  return (
    <div className="alert alert-error" role="alert">
      <span className="alert-icon" aria-hidden="true">
        !
      </span>
      <span className="alert-text">{errorMessage(error)}</span>
      {onRetry && (
        <button type="button" className="button button-small" onClick={onRetry}>
          Tekrar dene
        </button>
      )}
    </div>
  )
}

/** Friendly empty state: a small drawing and the message (and optionally a link in it). */
export function Empty({ children }: { children: ReactNode }) {
  return (
    <div className="empty-state">
      <svg className="empty-art" viewBox="0 0 64 64" aria-hidden="true">
        <rect x="8" y="12" width="48" height="44" rx="12" className="empty-art-card" />
        <rect x="8" y="12" width="48" height="14" rx="7" className="empty-art-top" />
        <circle cx="22" cy="10" r="4" className="empty-art-pin" />
        <circle cx="42" cy="10" r="4" className="empty-art-pin" />
        <circle cx="46" cy="46" r="9" className="empty-art-dot" />
      </svg>
      <p>{children}</p>
    </div>
  )
}

/**
 * Success message. With `celebrate` a short burst of confetti plays once (CSS only; nothing moves
 * when the user prefers reduced motion).
 */
export function Notice({ children, celebrate = false }: { children: ReactNode; celebrate?: boolean }) {
  return (
    <div className={`alert alert-success${celebrate ? ' alert-celebrate' : ''}`} role="status">
      {celebrate && (
        <span className="confetti" aria-hidden="true">
          {Array.from({ length: 14 }, (_, i) => (
            <span key={i} style={{ '--i': i } as CSSProperties} />
          ))}
        </span>
      )}
      <span className="alert-icon" aria-hidden="true">
        ✓
      </span>
      <span className="alert-text">{children}</span>
    </div>
  )
}
