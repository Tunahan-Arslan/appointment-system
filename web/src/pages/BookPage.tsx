import { useState } from 'react'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/endpoints'
import { ApiError } from '../api/http'
import { useAuth } from '../auth/useAuth'
import { useBusiness } from '../business/useBusiness'
import { SlotPicker } from '../components/SlotPicker'
import { Empty, ErrorBox, Loading } from '../components/Status'
import { formatDuration, formatPrice, formatRange, todayIn } from '../lib/format'
import { useLoad } from '../lib/useLoad'

/**
 * Booking in four steps: service → staff member → date and time → confirm.
 * The selections live in the URL (?service=&staff=&date=&start=), so a reload or the way through the
 * login page keeps them.
 */
export function BookPage() {
  const { timeZone } = useBusiness()
  const { session } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [params, setParams] = useSearchParams()

  const serviceId = Number(params.get('service')) || null
  const staffId = Number(params.get('staff')) || null
  const date = params.get('date') ?? todayIn(timeZone)
  const start = params.get('start')

  const [notes, setNotes] = useState('')
  const [submitting, setSubmitting] = useState(false)
  const [error, setError] = useState<unknown>()
  const [slotsVersion, setSlotsVersion] = useState(0)

  const services = useLoad((signal) => api.services(signal), 'services')
  const staff = useLoad(serviceId ? (signal) => api.staffForService(serviceId, signal) : null, `staff:${serviceId}`)

  const service = services.data?.find((s) => s.id === serviceId)
  const staffMember = staff.data?.find((s) => s.id === staffId)

  /** Changes some selections; `undefined` removes one. Later steps are reset by the caller. */
  function select(changes: Record<string, string | undefined>, replace = false) {
    setError(undefined)
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        for (const [key, value] of Object.entries(changes)) {
          if (value === undefined) next.delete(key)
          else next.set(key, value)
        }
        return next
      },
      { replace },
    )
  }

  async function confirm() {
    if (!serviceId || !staffId || !start) return
    setSubmitting(true)
    setError(undefined)
    try {
      await api.book({ serviceId, staffId, start, notes: notes.trim() || undefined })
      navigate('/appointments', { state: { notice: 'Randevunuz oluşturuldu.' } })
    } catch (err) {
      setError(err)
      setSubmitting(false)
      // The slot was taken or is no longer valid: show the current free times again.
      if (err instanceof ApiError && (err.status === 409 || err.status === 400)) {
        select({ start: undefined }, true)
        setError(err)
        setSlotsVersion((v) => v + 1)
      }
    }
  }

  const loginLink = `/login?next=${encodeURIComponent(location.pathname + location.search)}`
  const registerLink = `/register?next=${encodeURIComponent(location.pathname + location.search)}`

  return (
    <>
      <h1>Randevu al</h1>

      {/* Step 1: service */}
      <section className="card">
        <h2>1. Hizmet</h2>
        {service ? (
          <div className="summary">
            <div>
              <strong>{service.name}</strong>
              <span className="muted">
                {' '}
                · {formatDuration(service.durationMinutes)} · {formatPrice(service.price)}
              </span>
            </div>
            <button type="button" className="link-button" onClick={() => select({ service: undefined, staff: undefined, start: undefined })}>
              Değiştir
            </button>
          </div>
        ) : (
          <>
            {services.loading && !services.data && <Loading />}
            {services.error !== undefined && <ErrorBox error={services.error} onRetry={services.reload} />}
            {services.data?.length === 0 && <Empty>Şu anda sunulan bir hizmet yok.</Empty>}
            <ul className="choices">
              {services.data?.map((s) => (
                <li key={s.id}>
                  <button type="button" className="choice" onClick={() => select({ service: String(s.id), staff: undefined, start: undefined })}>
                    <strong>{s.name}</strong>
                    <span className="muted">
                      {formatDuration(s.durationMinutes)} · {formatPrice(s.price)}
                    </span>
                    {s.description && <span className="choice-description">{s.description}</span>}
                  </button>
                </li>
              ))}
            </ul>
          </>
        )}
      </section>

      {/* Step 2: staff member */}
      {service && (
        <section className="card">
          <h2>2. Personel</h2>
          {staffMember ? (
            <div className="summary">
              <div>
                <strong>{staffMember.fullName}</strong>
                {staffMember.title && <span className="muted"> · {staffMember.title}</span>}
              </div>
              <button type="button" className="link-button" onClick={() => select({ staff: undefined, start: undefined })}>
                Değiştir
              </button>
            </div>
          ) : (
            <>
              {staff.loading && !staff.data && <Loading />}
              {staff.error !== undefined && <ErrorBox error={staff.error} onRetry={staff.reload} />}
              {staff.data?.length === 0 && <Empty>Bu hizmeti veren personel yok.</Empty>}
              <ul className="choices">
                {staff.data?.map((s) => (
                  <li key={s.id}>
                    <button type="button" className="choice" onClick={() => select({ staff: String(s.id), start: undefined })}>
                      <strong>{s.fullName}</strong>
                      {s.title && <span className="muted">{s.title}</span>}
                    </button>
                  </li>
                ))}
              </ul>
            </>
          )}
        </section>
      )}

      {/* Step 3: date and time */}
      {service && staffMember && (
        <section className="card">
          <h2>3. Tarih ve saat</h2>
          <p className="muted">Saatler işletmenin saat dilimindedir ({timeZone}).</p>
          <SlotPicker
            staffId={staffMember.id}
            serviceId={service.id}
            date={date}
            onDateChange={(d) => select({ date: d, start: undefined }, true)}
            selected={start}
            onSelect={(s) => select({ start: s }, true)}
            reloadKey={slotsVersion}
          />
        </section>
      )}

      {error !== undefined && <ErrorBox error={error} />}

      {/* Step 4: confirm */}
      {service && staffMember && start && (
        <section className="card confirm">
          <h2>4. Onay</h2>
          <dl className="details">
            <dt>Hizmet</dt>
            <dd>{service.name}</dd>
            <dt>Personel</dt>
            <dd>{staffMember.fullName}</dd>
            <dt>Zaman</dt>
            <dd>{formatRange(start, new Date(Date.parse(start) + service.durationMinutes * 60_000).toISOString(), timeZone)}</dd>
            <dt>Ücret</dt>
            <dd>{formatPrice(service.price)}</dd>
          </dl>

          {!session && (
            <p>
              Randevuyu onaylamak için <Link to={loginLink}>giriş yapın</Link> ya da{' '}
              <Link to={registerLink}>kayıt olun</Link>. Seçimleriniz korunur.
            </p>
          )}
          {session && session.user.role !== 'Customer' && (
            <p className="alert alert-info">Randevu almak için müşteri hesabıyla giriş yapmalısınız.</p>
          )}
          {session?.user.role === 'Customer' && (
            <div className="form">
              <label>
                Not (isteğe bağlı)
                <textarea value={notes} maxLength={500} rows={2} onChange={(e) => setNotes(e.target.value)} />
              </label>
              <button type="button" className="button button-primary" disabled={submitting} onClick={confirm}>
                {submitting ? 'Kaydediliyor…' : 'Randevuyu onayla'}
              </button>
            </div>
          )}
        </section>
      )}
    </>
  )
}
