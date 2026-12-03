import { useState } from 'react'
import { useNavigate, useParams } from 'react-router'
import { api } from '../api/endpoints'
import { useAuth } from '../auth/useAuth'
import { ApiError } from '../api/http'
import type { Appointment } from '../api/types'
import { useBusiness } from '../business/useBusiness'
import { SlotPicker } from '../components/SlotPicker'
import { Empty, ErrorBox, Loading } from '../components/Status'
import { dateIn, formatRange } from '../lib/format'
import { useLoad } from '../lib/useLoad'
import { Page } from '../components/Page'

/** Customers come from and return to their own list; admins to the appointments page. */
function useBackLink() {
  const { session } = useAuth()
  return session?.user.role === 'Admin'
    ? { to: '/schedule', label: 'Randevular', notice: 'Randevu ertelendi.' }
    : { to: '/appointments', label: 'Randevularım', notice: 'Randevunuz ertelendi.' }
}

export function ReschedulePage() {
  const id = Number(useParams().id)
  const appointment = useLoad((signal) => api.appointment(id, signal), `appointment:${id}`)
  const back = useBackLink()

  return (
    <Page title="Randevuyu ertele" back={{ to: back.to, label: back.label }}>
      {appointment.loading && !appointment.data && <Loading />}
      {appointment.error !== undefined && <ErrorBox error={appointment.error} onRetry={appointment.reload} />}
      {appointment.data && <RescheduleForm appointment={appointment.data} />}
    </Page>
  )
}

function RescheduleForm({ appointment: a }: { appointment: Appointment }) {
  const { timeZone } = useBusiness()
  const navigate = useNavigate()
  const back = useBackLink()
  const isAdmin = useAuth().session?.user.role === 'Admin'
  const [staffId, setStaffId] = useState(a.staffId)
  const [date, setDate] = useState(() => dateIn(a.start, timeZone))
  const [start, setStart] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<unknown>()
  const [slotsVersion, setSlotsVersion] = useState(0)
  const [now] = useState(Date.now)
  const staff = useLoad((signal) => api.staffForService(a.serviceId, signal), `staff:${a.serviceId}`)

  if (a.status !== 'Scheduled' || Date.parse(a.start) <= now) {
    return <Empty>Bu randevu iptal edilmiş ya da başlamış; ertelenemez.</Empty>
  }

  const durationMs = Date.parse(a.end) - Date.parse(a.start)

  async function confirm() {
    if (!start) return
    setSubmitting(true)
    setError(undefined)
    try {
      await api.reschedule(a.id, { start, staffId })
      navigate(back.to, { state: { notice: back.notice } })
    } catch (err) {
      setError(err)
      setSubmitting(false)
      if (err instanceof ApiError && (err.status === 409 || err.status === 400)) {
        setStart(null)
        setSlotsVersion((v) => v + 1)
      }
    }
  }

  return (
    <>
      <section className="card">
        <h2>Mevcut randevu</h2>
        <p>
          <strong>{a.serviceName}</strong> · {a.staffName}
        </p>
        {isAdmin && <p className="muted">Müşteri: {a.customerName}</p>}
        <p>{formatRange(a.start, a.end, timeZone)}</p>
      </section>

      <section className="card">
        <h2>Yeni zaman</h2>
        <label className="form">
          Personel
          {staff.loading && !staff.data && <Loading />}
          {staff.error !== undefined && <ErrorBox error={staff.error} onRetry={staff.reload} />}
          {staff.data && (
            <select
              value={staffId}
              onChange={(e) => {
                setStaffId(Number(e.target.value))
                setStart(null)
              }}
            >
              {/* The current staff member may be missing from the list (e.g. no longer offers the service). */}
              {!staff.data.some((s) => s.id === a.staffId) && <option value={a.staffId}>{a.staffName}</option>}
              {staff.data.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.fullName}
                  {s.title ? ` · ${s.title}` : ''}
                </option>
              ))}
            </select>
          )}
        </label>
        <p className="muted">
          Saatler işletmenin saat dilimindedir ({timeZone}).
        </p>
        <SlotPicker
          staffId={staffId}
          serviceId={a.serviceId}
          date={date}
          onDateChange={(d) => {
            setDate(d)
            setStart(null)
          }}
          selected={start}
          onSelect={setStart}
          reloadKey={slotsVersion}
          reschedule={{ appointmentId: a.id, currentStart: staffId === a.staffId ? a.start : '' }}
        />
      </section>

      {error !== undefined && <ErrorBox error={error} />}

      {start && (
        <section className="card confirm">
          <p>
            Yeni zaman:{' '}
            <strong>{formatRange(start, new Date(Date.parse(start) + durationMs).toISOString(), timeZone)}</strong>
          </p>
          <button type="button" className="button button-primary" disabled={submitting} onClick={confirm}>
            {submitting ? 'Kaydediliyor…' : 'Ertelemeyi onayla'}
          </button>
        </section>
      )}
    </>
  )
}
