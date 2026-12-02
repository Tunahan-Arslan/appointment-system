import { useEffect, useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router'
import { api } from '../api/endpoints'
import type { Appointment } from '../api/types'
import { useBusiness } from '../business/useBusiness'
import { Empty, ErrorBox, Loading, Notice } from '../components/Status'
import { formatPrice, formatRange } from '../lib/format'
import { useLoad } from '../lib/useLoad'

const isUpcoming = (a: Appointment, now: number) => a.status === 'Scheduled' && Date.parse(a.start) > now

export function MyAppointmentsPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const [notice, setNotice] = useState<string | undefined>((location.state as { notice?: string } | null)?.notice)

  // Show the "booked" / "rescheduled" message once; a reload should not show it again.
  useEffect(() => {
    if (location.state) navigate(location.pathname, { replace: true, state: null })
  }, [location, navigate])
  const appointments = useLoad((signal) => api.myAppointments(signal), 'appointments')

  // "Now" is taken when the page opens; the API checks the real time on every change anyway.
  const [now] = useState(Date.now)
  const upcoming = appointments.data?.filter((a) => isUpcoming(a, now)) ?? []
  const past = appointments.data?.filter((a) => !isUpcoming(a, now)).reverse() ?? []

  return (
    <>
      <h1>Randevularım</h1>
      {notice && <Notice>{notice}</Notice>}
      {appointments.loading && <Loading />}
      {appointments.error !== undefined && <ErrorBox error={appointments.error} onRetry={appointments.reload} />}

      {appointments.data && (
        <>
          <section>
            <h2>Yaklaşan</h2>
            {upcoming.length === 0 ? (
              <Empty>
                Yaklaşan randevunuz yok. <Link to="/">Randevu alın</Link>.
              </Empty>
            ) : (
              <ul className="list">
                {upcoming.map((a) => (
                  <AppointmentItem
                    key={a.id}
                    appointment={a}
                    upcoming
                    onCancelled={() => {
                      setNotice('Randevunuz iptal edildi.')
                      appointments.reload()
                    }}
                  />
                ))}
              </ul>
            )}
          </section>

          {past.length > 0 && (
            <section>
              <h2>Geçmiş ve iptal edilen</h2>
              <ul className="list">
                {past.map((a) => (
                  <AppointmentItem key={a.id} appointment={a} upcoming={false} />
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </>
  )
}

interface ItemProps {
  appointment: Appointment
  upcoming: boolean
  onCancelled?: () => void
}

function AppointmentItem({ appointment: a, upcoming, onCancelled }: ItemProps) {
  const { timeZone } = useBusiness()
  const [confirming, setConfirming] = useState(false)
  const [cancelling, setCancelling] = useState(false)
  const [error, setError] = useState<unknown>()

  async function cancel() {
    setCancelling(true)
    setError(undefined)
    try {
      await api.cancel(a.id)
      onCancelled?.()
    } catch (err) {
      setError(err)
      setCancelling(false)
      setConfirming(false)
    }
  }

  return (
    <li className={`card appointment${upcoming ? '' : ' appointment-past'}`}>
      <div className="appointment-head">
        <strong>{a.serviceName}</strong>
        <span className={`badge ${a.status === 'Cancelled' ? 'badge-cancelled' : upcoming ? 'badge-scheduled' : ''}`}>
          {a.status === 'Cancelled' ? 'İptal edildi' : upcoming ? 'Planlandı' : 'Geçmiş'}
        </span>
      </div>
      <p>{formatRange(a.start, a.end, timeZone)}</p>
      <p className="muted">
        {a.staffName} · {formatPrice(a.price)}
      </p>
      {a.notes && <p className="muted">Not: {a.notes}</p>}
      {error !== undefined && <ErrorBox error={error} />}

      {upcoming && onCancelled && (
        <div className="actions">
          {confirming ? (
            // "Vazgeç" comes first so that a double click on "İptal et" cannot hit the confirm button.
            <>
              <span className="actions-question">Randevu iptal edilsin mi?</span>
              <button type="button" className="button" disabled={cancelling} onClick={() => setConfirming(false)}>
                Vazgeç
              </button>
              <button type="button" className="button button-danger" disabled={cancelling} onClick={cancel}>
                {cancelling ? 'İptal ediliyor…' : 'Evet, iptal et'}
              </button>
            </>
          ) : (
            <>
              <Link className="button" to={`/appointments/${a.id}/reschedule`}>
                Ertele
              </Link>
              <button type="button" className="button" onClick={() => setConfirming(true)}>
                İptal et
              </button>
            </>
          )}
        </div>
      )}
    </li>
  )
}
