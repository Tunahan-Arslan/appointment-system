import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { api } from '../../api/endpoints'
import { ApiError } from '../../api/http'
import type { StaffDetails } from '../../api/types'
import { Field } from '../../components/Field'
import { Empty, ErrorBox, Loading, Notice } from '../../components/Status'
import { WorkingHoursEditor } from '../../components/WorkingHoursEditor'
import { useFlashNotice } from '../../lib/useFlashNotice'
import { useLoad } from '../../lib/useLoad'
import { compact, nameError, normalizePhone, phoneError } from '../../lib/validation'
import { Page } from '../../components/Page'

/** Admin: one staff member's details, status, services and working hours. */
export function AdminStaffDetailPage() {
  const id = Number(useParams().id)
  const details = useLoad((signal) => api.staffDetails(id, signal), `staff-details:${id}`)
  const [notice, setNotice] = useFlashNotice()

  const changed = (message: string) => {
    setNotice(message)
    details.reload()
  }

  return (
    <Page title={details.data?.fullName ?? 'Personel'} back={{ to: '/admin/staff', label: 'Personel' }}>
      {details.loading && !details.data && <Loading />}
      {details.error !== undefined && <ErrorBox error={details.error} onRetry={details.reload} />}
      {details.data && (
        <>
          {notice && <Notice>{notice}</Notice>}
          <section className="card">
            <h2>Bilgiler</h2>
            <InfoForm staff={details.data} onSaved={() => changed('Bilgiler kaydedildi.')} />
          </section>
          <section className="card">
            <h2>Durum</h2>
            <StatusSection staff={details.data} onChanged={changed} />
          </section>
          <section className="card">
            <h2>Verdiği hizmetler</h2>
            <ServicesForm staff={details.data} onSaved={() => changed('Hizmetler kaydedildi.')} />
          </section>
          <section className="card">
            <h2>Çalışma saatleri</h2>
            <WorkingHoursEditor staffId={details.data.id} />
          </section>
        </>
      )}
    </Page>
  )
}

function InfoForm({ staff, onSaved }: { staff: StaffDetails; onSaved: () => void }) {
  const [fullName, setFullName] = useState(staff.fullName)
  const [title, setTitle] = useState(staff.title ?? '')
  const [phone, setPhone] = useState(staff.phoneNumber ?? '')
  const [errors, setErrors] = useState<{ fullName?: string; phone?: string }>({})
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()

  async function submit(e: FormEvent) {
    e.preventDefault()
    const found = compact({ fullName: nameError(fullName), phone: phoneError(phone) })
    setErrors(found)
    if (Object.keys(found).length > 0) return

    setSaving(true)
    setError(undefined)
    try {
      await api.updateStaff(staff.id, {
        fullName: fullName.trim(),
        title: title.trim() || null,
        phoneNumber: phone ? normalizePhone(phone) : null,
        isActive: staff.isActive,
      })
      onSaved()
    } catch (err) {
      setError(err)
    } finally {
      setSaving(false)
    }
  }

  return (
    <form className="form" onSubmit={submit} noValidate>
      <p className="muted">E-posta (giriş adı): {staff.email}</p>
      <Field label="Ad soyad" maxLength={100} value={fullName} onChange={(e) => setFullName(e.target.value)} error={errors.fullName} />
      <Field label="Unvan (isteğe bağlı)" maxLength={100} value={title} onChange={(e) => setTitle(e.target.value)} />
      <Field label="Telefon (isteğe bağlı)" type="tel" value={phone} onChange={(e) => setPhone(e.target.value)} error={errors.phone} />
      {error !== undefined && <ErrorBox error={error} />}
      <div>
        <button type="submit" className="button button-primary" disabled={saving}>
          {saving ? 'Kaydediliyor…' : 'Bilgileri kaydet'}
        </button>
      </div>
    </form>
  )
}

function StatusSection({ staff, onChanged }: { staff: StaffDetails; onChanged: (message: string) => void }) {
  const [confirming, setConfirming] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<unknown>()

  async function run(action: () => Promise<unknown>, message: string) {
    setBusy(true)
    setError(undefined)
    try {
      await action()
      setConfirming(false)
      onChanged(message)
    } catch (err) {
      setError(err)
      setConfirming(false)
    } finally {
      setBusy(false)
    }
  }

  const deactivate = () => run(() => api.deactivateStaff(staff.id), 'Personel pasifleştirildi; artık giriş yapamaz ve randevu alamaz.')
  const activate = () =>
    run(
      () =>
        api.updateStaff(staff.id, {
          fullName: staff.fullName,
          title: staff.title,
          phoneNumber: staff.phoneNumber,
          isActive: true,
        }),
      'Personel yeniden aktif.',
    )

  // The API refuses deactivation while appointments are upcoming (409, D-35); offer the way to them.
  const hasUpcoming = error instanceof ApiError && error.status === 409

  return (
    <>
      <p>
        {staff.isActive
          ? 'Aktif: randevu alınabilir ve giriş yapabilir.'
          : 'Pasif: listelerde görünmez, randevu alınamaz ve giriş yapamaz.'}
      </p>
      {error !== undefined && <ErrorBox error={error} />}
      {hasUpcoming && (
        <p>
          <Link to={`/schedule?staff=${staff.id}`}>Bu personelin randevularını göster</Link>
        </p>
      )}
      <div className="actions">
        {!staff.isActive && (
          <button type="button" className="button" disabled={busy} onClick={activate}>
            Aktifleştir
          </button>
        )}
        {staff.isActive && !confirming && (
          <button type="button" className="button" onClick={() => setConfirming(true)}>
            Pasifleştir
          </button>
        )}
        {staff.isActive && confirming && (
          <>
            <span className="actions-question">Personel pasifleştirilsin mi? Giriş yapamaz ve randevu alınamaz.</span>
            <button type="button" className="button" disabled={busy} onClick={() => setConfirming(false)}>
              Vazgeç
            </button>
            <button type="button" className="button button-danger" disabled={busy} onClick={deactivate}>
              {busy ? 'Pasifleştiriliyor…' : 'Evet, pasifleştir'}
            </button>
          </>
        )}
      </div>
    </>
  )
}

function ServicesForm({ staff, onSaved }: { staff: StaffDetails; onSaved: () => void }) {
  const services = useLoad((signal) => api.services(signal), 'services:active')
  const [selected, setSelected] = useState(() => new Set(staff.services.map((s) => s.id)))
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()

  const toggle = (id: number) =>
    setSelected((s) => {
      const next = new Set(s)
      if (next.has(id)) next.delete(id)
      else next.add(id)
      return next
    })

  async function submit(e: FormEvent) {
    e.preventDefault()
    setSaving(true)
    setError(undefined)
    try {
      await api.setStaffServices(staff.id, [...selected])
      onSaved()
    } catch (err) {
      setError(err)
    } finally {
      setSaving(false)
    }
  }

  if (services.loading && !services.data) return <Loading />
  if (services.error !== undefined) return <ErrorBox error={services.error} onRetry={services.reload} />
  const inactive = staff.inactiveServices
  if (services.data?.length === 0 && inactive.length === 0) {
    return (
      <Empty>
        Aktif hizmet yok. Önce <Link to="/admin/services">hizmet ekleyin</Link>.
      </Empty>
    )
  }

  return (
    <form onSubmit={submit}>
      <div className="checkbox-list">
        {services.data?.map((s) => (
          <label key={s.id} className="checkbox">
            <input type="checkbox" checked={selected.has(s.id)} onChange={() => toggle(s.id)} />
            {s.name}
          </label>
        ))}
        {/* Shown so the admin knows they exist; the API keeps them on save (D-47). */}
        {inactive.map((s) => (
          <label key={s.id} className="checkbox inactive">
            <input type="checkbox" checked disabled />
            {s.name} (pasif hizmet)
          </label>
        ))}
      </div>
      {inactive.length > 0 && (
        <p className="muted">
          Pasif hizmetlerin ataması korunur; hizmet yeniden aktifleştirilince personel bu hizmeti tekrar verir.
        </p>
      )}
      {error !== undefined && <ErrorBox error={error} />}
      <button type="submit" className="button button-primary" disabled={saving}>
        {saving ? 'Kaydediliyor…' : 'Hizmetleri kaydet'}
      </button>
    </form>
  )
}
