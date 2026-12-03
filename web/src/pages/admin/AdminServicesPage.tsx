import { useState, type FormEvent } from 'react'
import { api } from '../../api/endpoints'
import type { Service } from '../../api/types'
import { Field, TextAreaField } from '../../components/Field'
import { Empty, ErrorBox, Loading, Notice } from '../../components/Status'
import { formatDuration, formatPrice } from '../../lib/format'
import { useLoad } from '../../lib/useLoad'
import { compact, nameError } from '../../lib/validation'
import { Page } from '../../components/Page'

/** Admin: list (including inactive), create, edit, deactivate and reactivate services. */
export function AdminServicesPage() {
  const services = useLoad((signal) => api.services(signal, true), 'services:all')
  const [editing, setEditing] = useState<number | 'new' | null>(null)
  const [notice, setNotice] = useState<string>()

  const done = (message: string) => {
    setEditing(null)
    setNotice(message)
    services.reload()
  }

  return (
    <Page title="Hizmetler" width="wide">
      {notice && <Notice>{notice}</Notice>}

      {editing === 'new' ? (
        <section className="card">
          <h2>Yeni hizmet</h2>
          <ServiceForm onSaved={() => done('Hizmet oluşturuldu.')} onCancel={() => setEditing(null)} />
        </section>
      ) : (
        <p>
          <button
            type="button"
            className="button button-primary"
            onClick={() => {
              setEditing('new')
              setNotice(undefined)
            }}
          >
            Yeni hizmet
          </button>
        </p>
      )}

      {services.loading && !services.data && <Loading />}
      {services.error !== undefined && <ErrorBox error={services.error} onRetry={services.reload} />}
      {services.data?.length === 0 && <Empty>Henüz hizmet yok.</Empty>}
      <ul className="list">
        {services.data?.map((s) =>
          editing === s.id ? (
            <li key={s.id} className="card">
              <h2>{s.name} · düzenle</h2>
              <ServiceForm service={s} onSaved={() => done('Hizmet güncellendi.')} onCancel={() => setEditing(null)} />
            </li>
          ) : (
            <ServiceItem
              key={s.id}
              service={s}
              onEdit={() => {
                setEditing(s.id)
                setNotice(undefined)
              }}
              onChanged={done}
            />
          ),
        )}
      </ul>
    </Page>
  )
}

function ServiceItem(props: { service: Service; onEdit: () => void; onChanged: (message: string) => void }) {
  const { service: s, onEdit, onChanged } = props
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()

  async function toggle() {
    setBusy(true)
    setError(undefined)
    try {
      if (s.isActive) {
        await api.deactivateService(s.id)
        onChanged(`"${s.name}" pasifleştirildi. Yeni randevu alınamaz; mevcut randevular geçerli.`)
      } else {
        const { name, description, durationMinutes, price } = s
        await api.updateService(s.id, { name, description, durationMinutes, price, isActive: true })
        onChanged(`"${s.name}" yeniden aktif.`)
      }
    } catch (err) {
      setError(err)
      setBusy(false)
    }
  }

  return (
    <li className={`card${s.isActive ? '' : ' inactive'}`}>
      <div className="appointment-head">
        <strong>{s.name}</strong>
        <span className={`badge ${s.isActive ? 'badge-scheduled' : 'badge-cancelled'}`}>{s.isActive ? 'Aktif' : 'Pasif'}</span>
      </div>
      <p className="muted">
        {formatDuration(s.durationMinutes)} · {formatPrice(s.price)}
      </p>
      {s.description && <p className="muted">{s.description}</p>}
      {error !== undefined && <ErrorBox error={error} />}
      <div className="actions">
        <button type="button" className="button" onClick={onEdit}>
          Düzenle
        </button>
        <button type="button" className="button" disabled={busy} onClick={toggle}>
          {s.isActive ? 'Pasifleştir' : 'Aktifleştir'}
        </button>
      </div>
    </li>
  )
}

interface FormFields {
  name: string
  description: string
  durationMinutes: string
  price: string
}

function validate(f: FormFields) {
  const duration = Number(f.durationMinutes)
  const price = Number(f.price.replace(',', '.'))
  return compact({
    name: nameError(f.name),
    durationMinutes:
      !Number.isInteger(duration) || duration < 5 || duration > 480 || duration % 5 !== 0
        ? 'Süre 5 ile 480 dakika arasında ve 5\'in katı olmalı.'
        : undefined,
    price: f.price.trim() === '' || Number.isNaN(price) || price < 0 || price > 1_000_000 ? 'Ücret 0 ile 1.000.000 arasında olmalı.' : undefined,
  })
}

function ServiceForm({ service, onSaved, onCancel }: { service?: Service; onSaved: () => void; onCancel: () => void }) {
  const [fields, setFields] = useState<FormFields>({
    name: service?.name ?? '',
    description: service?.description ?? '',
    durationMinutes: String(service?.durationMinutes ?? 30),
    price: String(service?.price ?? ''),
  })
  const [errors, setErrors] = useState<Partial<FormFields>>({})
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()
  const set = (name: keyof FormFields) => (e: { target: { value: string } }) =>
    setFields((f) => ({ ...f, [name]: e.target.value }))

  async function submit(e: FormEvent) {
    e.preventDefault()
    const found = validate(fields)
    setErrors(found)
    if (Object.keys(found).length > 0) return

    const body = {
      name: fields.name.trim(),
      description: fields.description.trim() || null,
      durationMinutes: Number(fields.durationMinutes),
      price: Number(fields.price.replace(',', '.')),
    }
    setSaving(true)
    setError(undefined)
    try {
      if (service) await api.updateService(service.id, { ...body, isActive: service.isActive })
      else await api.createService(body)
      onSaved()
    } catch (err) {
      setError(err)
      setSaving(false)
    }
  }

  return (
    <form className="form" onSubmit={submit} noValidate>
      {service && (
        <p className="muted">Süre ve ücret değişikliği mevcut randevuları etkilemez; onlar alındıkları andaki değerleri korur.</p>
      )}
      <Field label="Ad" maxLength={100} value={fields.name} onChange={set('name')} error={errors.name} />
      <TextAreaField label="Açıklama (isteğe bağlı)" maxLength={500} rows={2} value={fields.description} onChange={set('description')} />
      <div className="form-row">
        <Field
          label="Süre (dakika)"
          type="number"
          min={5}
          max={480}
          step={5}
          value={fields.durationMinutes}
          onChange={set('durationMinutes')}
          error={errors.durationMinutes}
        />
        <Field
          label="Ücret (₺)"
          type="number"
          min={0}
          step={0.01}
          inputMode="decimal"
          value={fields.price}
          onChange={set('price')}
          error={errors.price}
        />
      </div>
      {error !== undefined && <ErrorBox error={error} />}
      <div className="actions">
        <button type="button" className="button" onClick={onCancel} disabled={saving}>
          Vazgeç
        </button>
        <button type="submit" className="button button-primary" disabled={saving}>
          {saving ? 'Kaydediliyor…' : 'Kaydet'}
        </button>
      </div>
    </form>
  )
}
