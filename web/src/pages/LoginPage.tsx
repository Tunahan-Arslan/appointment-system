import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { ErrorBox } from '../components/Status'
import { safeNext } from '../lib/redirect'
import { Page } from '../components/Page'

export function LoginPage() {
  const { session, ended, login } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = safeNext(params.get('next'))

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<unknown>()

  if (session && !submitting) return <Navigate to={next} replace />

  async function submit(e: FormEvent) {
    e.preventDefault()
    setSubmitting(true)
    setError(undefined)
    try {
      await login(email, password)
      navigate(next, { replace: true })
    } catch (err) {
      setError(err)
      setSubmitting(false)
    }
  }

  return (
    <Page title="Giriş yap" subtitle="Randevularını görmek ve yeni randevu almak için." width="narrow">
      <section className="card">
      {ended === 'expired' && <p className="alert alert-info">Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.</p>}
      {error !== undefined && <ErrorBox error={error} />}
      <form onSubmit={submit} className="form">
        <label>
          E-posta
          <input type="email" autoComplete="email" required value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label>
          Şifre
          <input
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>
        <button type="submit" className="button button-primary" disabled={submitting}>
          {submitting ? 'Giriş yapılıyor…' : 'Giriş yap'}
        </button>
      </form>
      <p className="muted">
        Hesabınız yok mu? <Link to={`/register?next=${encodeURIComponent(next)}`}>Kayıt olun</Link>
      </p>
      </section>
    </Page>
  )
}
