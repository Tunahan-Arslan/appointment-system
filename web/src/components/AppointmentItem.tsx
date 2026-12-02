import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/endpoints'
import type { Appointment } from '../api/types'
import { useBusiness } from '../business/useBusiness'
import { formatPrice, formatRange } from '../lib/format'
import { ErrorBox } from './Status'

interface Props {
  appointment: Appointment
  upcoming: boolean
  /** Staff and admins see who the customer is. */
  showCustomer?: boolean
  /** Hidden on a staff member's own list, where it is always their name. */
  showStaff?: boolean
  /** Link to the reschedule page; omitted for roles that may not reschedule (staff). */
  rescheduleTo?: string
  /** Shows the cancel button; called after a successful cancel. */
  onCancelled?: () => void
}

/** One appointment card with optional cancel (two-step) and reschedule actions. */
export function AppointmentItem(props: Props) {
  const { appointment: a, upcoming, showCustomer, showStaff = true, rescheduleTo, onCancelled } = props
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
        {[showCustomer && `Müşteri: ${a.customerName}`, showStaff && (showCustomer ? `Personel: ${a.staffName}` : a.staffName), formatPrice(a.price)]
          .filter(Boolean)
          .join(' · ')}
      </p>
      {a.notes && <p className="muted">Not: {a.notes}</p>}
      {error !== undefined && <ErrorBox error={error} />}

      {upcoming && (onCancelled || rescheduleTo) && (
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
              {rescheduleTo && (
                <Link className="button" to={rescheduleTo}>
                  Ertele
                </Link>
              )}
              {onCancelled && (
                <button type="button" className="button" onClick={() => setConfirming(true)}>
                  İptal et
                </button>
              )}
            </>
          )}
        </div>
      )}
    </li>
  )
}
