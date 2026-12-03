import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { api } from '../../api/endpoints'
import { Field } from '../../components/Field'
import { Empty, ErrorBox, Loading } from '../../components/Status'
import { useLoad } from '../../lib/useLoad'
import { compact, emailError, nameError, normalizePhone, passwordError, phoneError } from '../../lib/validation'
import { Page } from '../../components/Page'

/** Admin: all staff members (including inactive) and the only way to create a staff account (D-32). */
export function AdminStaffPage() {
  const staff = useLoad((signal) => api.staff({ includeInactive: true }, signal), 'staff:all')
  const [creating, setCreating] = useState(false)

  return (
    <Page title="Personel" width="wide">
      {creating ? (
        <section className="card">
          <h2>Yeni personel</h2>
          <CreateStaffForm onCancel={() => setCreating(false)} />
        </section>
      ) : (
        <p>
          <button type="button" className="button button-primary" onClick={() => setCreating(true)}>
            Yeni personel
          </button>
        </p>
      )}

      {staff.loading && !staff.data && <Loading />}
      {staff.error !== undefined && <ErrorBox error={staff.error} onRetry={staff.reload} />}
      {staff.data?.length === 0 && <Empty>Henüz personel yok.</Empty>}
      <ul className="list">
        {staff.data?.map((s) => (
          <li key={s.id} className={`card${s.isActive ? '' : ' inactive'}`}>
            <div className="appointment-head">
              <strong>{s.fullName}</strong>
              <span className={`badge ${s.isActive ? 'badge-scheduled' : 'badge-cancelled'}`}>
                {s.isActive ? 'Aktif' : 'Pasif'}
              </span>
            </div>
            {s.title && <p className="muted">{s.title}</p>}
            <p className="muted">
              {s.services.length ? s.services.map((x) => x.name).join(', ') : 'Hizmet atanmamış'}
            </p>
            <div className="actions">
              <Link className="button" to={`/admin/staff/${s.id}`}>
                Yönet
              </Link>
            </div>
          </li>
        ))}
      </ul>
    </Page>
  )
}

interface Fields {
  fullName: string
  email: string
  password: string
  phoneNumber: string
  title: string
}

function CreateStaffForm({ onCancel }: { onCancel: () => void }) {
  const navigate = useNavigate()
  const [fields, setFields] = useState<Fields>({ fullName: '', email: '', password: '', phoneNumber: '', title: '' })
  const [errors, setErrors] = useState<Partial<Fields>>({})
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()
  const set = (name: keyof Fields) => (e: { target: { value: string } }) =>
    setFields((f) => ({ ...f, [name]: e.target.value }))

  async function submit(e: FormEvent) {
    e.preventDefault()
    const found = compact({
      fullName: nameError(fields.fullName),
      email: emailError(fields.email),
      password: passwordError(fields.password),
      phoneNumber: phoneError(fields.phoneNumber),
      title: fields.title.length > 100 ? 'En fazla 100 karakter girilebilir.' : undefined,
    })
    setErrors(found)
    if (Object.keys(found).length > 0) return

    setSaving(true)
    setError(undefined)
    try {
      const staff = await api.createStaff({
        fullName: fields.fullName.trim(),
        email: fields.email.trim(),
        password: fields.password,
        phoneNumber: fields.phoneNumber ? normalizePhone(fields.phoneNumber) : null,
        title: fields.title.trim() || null,
      })
      navigate(`/admin/staff/${staff.id}`, {
        state: { notice: 'Personel oluşturuldu. Şimdi verdiği hizmetleri ve çalışma saatlerini girin.' },
      })
    } catch (err) {
      setError(err)
      setSaving(false)
    }
  }

  return (
    <form className="form" onSubmit={submit} noValidate>
      <p className="muted">
        Personel bu e-posta ve şifreyle giriş yapar. Şifreyi personele güvenli bir yoldan iletin.
      </p>
      <Field label="Ad soyad" maxLength={100} value={fields.fullName} onChange={set('fullName')} error={errors.fullName} />
      <Field label="Unvan (isteğe bağlı)" maxLength={100} placeholder="Kuaför" value={fields.title} onChange={set('title')} error={errors.title} />
      <Field label="E-posta" type="email" autoComplete="off" value={fields.email} onChange={set('email')} error={errors.email} />
      <Field
        label="Başlangıç şifresi (en az 8 karakter)"
        type="password"
        autoComplete="new-password"
        value={fields.password}
        onChange={set('password')}
        error={errors.password}
      />
      <Field
        label="Telefon (isteğe bağlı)"
        type="tel"
        placeholder="05551234567"
        value={fields.phoneNumber}
        onChange={set('phoneNumber')}
        error={errors.phoneNumber}
      />
      {error !== undefined && <ErrorBox error={error} />}
      <div className="actions">
        <button type="button" className="button" onClick={onCancel} disabled={saving}>
          Vazgeç
        </button>
        <button type="submit" className="button button-primary" disabled={saving}>
          {saving ? 'Kaydediliyor…' : 'Personeli oluştur'}
        </button>
      </div>
    </form>
  )
}
