import { useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/endpoints'
import { useAuth } from '../auth/useAuth'
import { Field } from '../components/Field'
import { ErrorBox } from '../components/Status'
import { safeNext } from '../lib/redirect'
import { compact, emailError, nameError, normalizePhone, passwordError, phoneError } from '../lib/validation'
import { Page } from '../components/Page'

interface Fields {
  fullName: string
  email: string
  password: string
  phoneNumber: string
}

const validate = (f: Fields) =>
  compact({
    fullName: nameError(f.fullName),
    email: emailError(f.email),
    password: passwordError(f.password),
    phoneNumber: phoneError(f.phoneNumber),
  })

export function RegisterPage() {
  const { session, login } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = safeNext(params.get('next'))

  const [fields, setFields] = useState<Fields>({ fullName: '', email: '', password: '', phoneNumber: '' })
  const [fieldErrors, setFieldErrors] = useState<Partial<Fields>>({})
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<unknown>()

  if (session && !submitting) return <Navigate to={next} replace />

  const set = (name: keyof Fields) => (e: { target: { value: string } }) =>
    setFields((f) => ({ ...f, [name]: e.target.value }))

  async function submit(e: FormEvent) {
    e.preventDefault()
    const errors = validate(fields)
    setFieldErrors(errors)
    if (Object.keys(errors).length > 0) return

    setSubmitting(true)
    setError(undefined)
    try {
      await api.register({
        fullName: fields.fullName.trim(),
        email: fields.email.trim(),
        password: fields.password,
        phoneNumber: fields.phoneNumber ? normalizePhone(fields.phoneNumber) : undefined,
      })
    } catch (err) {
      setError(err)
      setSubmitting(false)
      return
    }
    try {
      await login(fields.email.trim(), fields.password)
      navigate(next, { replace: true })
    } catch {
      // The account exists now; let the user log in by hand (e.g. after a 429).
      navigate(`/login?next=${encodeURIComponent(next)}`, { replace: true })
    }
  }

  return (
    <Page title="Kayıt ol" subtitle="Bir dakikada hesabını oluştur." width="narrow">
      <section className="card">
      {error !== undefined && <ErrorBox error={error} />}
      <form onSubmit={submit} className="form" noValidate>
        <Field label="Ad soyad" autoComplete="name" maxLength={100} value={fields.fullName} onChange={set('fullName')} error={fieldErrors.fullName} />
        <Field label="E-posta" type="email" autoComplete="email" maxLength={256} value={fields.email} onChange={set('email')} error={fieldErrors.email} />
        <Field
          label="Şifre (en az 8 karakter)"
          type="password"
          autoComplete="new-password"
          value={fields.password}
          onChange={set('password')}
          error={fieldErrors.password}
        />
        <Field
          label="Telefon (isteğe bağlı)"
          type="tel"
          autoComplete="tel"
          placeholder="05551234567"
          value={fields.phoneNumber}
          onChange={set('phoneNumber')}
          error={fieldErrors.phoneNumber}
        />
        <button type="submit" className="button button-primary" disabled={submitting}>
          {submitting ? 'Kaydediliyor…' : 'Kayıt ol'}
        </button>
      </form>
      <p className="muted">
        Zaten hesabınız var mı? <Link to={`/login?next=${encodeURIComponent(next)}`}>Giriş yapın</Link>
      </p>
      </section>
    </Page>
  )
}
