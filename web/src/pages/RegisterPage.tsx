import { useState, type FormEvent, type InputHTMLAttributes } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/endpoints'
import { useAuth } from '../auth/useAuth'
import { ErrorBox } from '../components/Status'
import { safeNext } from '../lib/redirect'

// Same rules as the API (RegisterRequest); checked here first so the user gets Turkish messages per field.
const e164 = /^\+[1-9]\d{7,14}$/

/** Accepts "0555 123 45 67" and turns it into "+905551234567"; other input is only stripped of spaces. */
function normalizePhone(value: string) {
  const compact = value.replace(/[\s()-]/g, '')
  return /^0\d{10}$/.test(compact) ? `+9${compact}` : compact
}

interface Fields {
  fullName: string
  email: string
  password: string
  phoneNumber: string
}

function validate(f: Fields): Partial<Record<keyof Fields, string>> {
  const errors: Partial<Record<keyof Fields, string>> = {}
  if (f.fullName.trim().length < 2) errors.fullName = 'Ad soyad en az 2 karakter olmalı.'
  if (!/^\S+@\S+\.\S+$/.test(f.email.trim())) errors.email = 'Geçerli bir e-posta adresi girin.'
  if (f.password.length < 8) errors.password = 'Şifre en az 8 karakter olmalı.'
  if (f.password.length > 128) errors.password = 'Şifre en fazla 128 karakter olabilir.'
  if (f.phoneNumber && !e164.test(normalizePhone(f.phoneNumber)))
    errors.phoneNumber = 'Telefonu 05551234567 veya +905551234567 biçiminde girin.'
  return errors
}

export function RegisterPage() {
  const { session, login } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const next = safeNext(params.get('next'))

  const [fields, setFields] = useState<Fields>({ fullName: '', email: '', password: '', phoneNumber: '' })
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<keyof Fields, string>>>({})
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

  const field = (name: keyof Fields, label: string, input: InputHTMLAttributes<HTMLInputElement>) => (
    <label>
      {label}
      <input
        {...input}
        value={fields[name]}
        onChange={set(name)}
        aria-invalid={fieldErrors[name] ? true : undefined}
        aria-describedby={fieldErrors[name] ? `${name}-error` : undefined}
      />
      {fieldErrors[name] && (
        <span id={`${name}-error`} className="field-error">
          {fieldErrors[name]}
        </span>
      )}
    </label>
  )

  return (
    <section className="card narrow">
      <h1>Kayıt ol</h1>
      {error !== undefined && <ErrorBox error={error} />}
      <form onSubmit={submit} className="form" noValidate>
        {field('fullName', 'Ad soyad', { autoComplete: 'name', maxLength: 100 })}
        {field('email', 'E-posta', { type: 'email', autoComplete: 'email', maxLength: 256 })}
        {field('password', 'Şifre (en az 8 karakter)', { type: 'password', autoComplete: 'new-password' })}
        {field('phoneNumber', 'Telefon (isteğe bağlı)', { type: 'tel', autoComplete: 'tel', placeholder: '05551234567' })}
        <button type="submit" className="button button-primary" disabled={submitting}>
          {submitting ? 'Kaydediliyor…' : 'Kayıt ol'}
        </button>
      </form>
      <p className="muted">
        Zaten hesabınız var mı? <Link to={`/login?next=${encodeURIComponent(next)}`}>Giriş yapın</Link>
      </p>
    </section>
  )
}
