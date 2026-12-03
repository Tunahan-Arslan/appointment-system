import { useState, type ReactNode } from 'react'
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router'
import { api } from '../api/endpoints'
import { ApiError } from '../api/http'
import { useAuth } from '../auth/useAuth'
import { useBusiness } from '../business/useBusiness'
import { Avatar } from '../components/Avatar'
import { Page } from '../components/Page'
import { SlotPicker } from '../components/SlotPicker'
import { Empty, ErrorBox, Loading } from '../components/Status'
import { formatDuration, formatPrice, formatRange, todayIn } from '../lib/format'
import { useLoad } from '../lib/useLoad'

/**
 * Booking: 1. service, 2. staff member, 3. date and time, with a summary card that confirms.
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
  const ready = Boolean(service && staffMember && start)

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
      navigate('/appointments', { state: { notice: 'Randevun oluşturuldu. Görüşmek üzere!', celebrate: true } })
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
  const end = service && start ? new Date(Date.parse(start) + service.durationMinutes * 60_000).toISOString() : null

  return (
    <Page hero width="wide" title="Saçın için doğru saati seç!" subtitle="Hizmeti, ustanı ve saatini seç, randevun hazır.">
      <div className="book-layout">
        <div className="book-steps">
          <Step n={1} title="Hizmet" done={Boolean(service)}>
            {services.loading && !services.data && <Loading text="Hizmetler yükleniyor…" />}
            {services.error !== undefined && <ErrorBox error={services.error} onRetry={services.reload} />}
            {services.data?.length === 0 && <Empty>Şu anda sunulan bir hizmet yok.</Empty>}
            <ul className="options options-services">
              {services.data?.map((s) => (
                <li key={s.id}>
                  <button
                    type="button"
                    className="option"
                    aria-pressed={s.id === serviceId}
                    onClick={() => s.id !== serviceId && select({ service: String(s.id), staff: undefined, start: undefined })}
                  >
                    <span className="option-title">{s.name}</span>
                    <span className="option-meta">{formatDuration(s.durationMinutes)}</span>
                    <span className="option-price">{formatPrice(s.price)}</span>
                    {s.description && <span className="option-description">{s.description}</span>}
                  </button>
                </li>
              ))}
            </ul>
          </Step>

          <Step n={2} title="Personel" done={Boolean(staffMember)}>
            {!service && <p className="step-hint">Önce bir hizmet seç.</p>}
            {service && (
              <>
                {staff.loading && !staff.data && <Loading text="Personel yükleniyor…" count={2} />}
                {staff.error !== undefined && <ErrorBox error={staff.error} onRetry={staff.reload} />}
                {staff.data?.length === 0 && <Empty>Bu hizmeti veren personel yok.</Empty>}
                <ul className="options options-staff">
                  {staff.data?.map((s) => (
                    <li key={s.id}>
                      <button
                        type="button"
                        className="option option-person"
                        aria-pressed={s.id === staffId}
                        onClick={() => s.id !== staffId && select({ staff: String(s.id), start: undefined })}
                      >
                        <Avatar name={s.fullName} />
                        <span className="option-person-text">
                          <span className="option-title">{s.fullName}</span>
                          {s.title && <span className="option-meta">{s.title}</span>}
                        </span>
                      </button>
                    </li>
                  ))}
                </ul>
              </>
            )}
          </Step>

          <Step n={3} title="Saat" done={Boolean(start)}>
            {!(service && staffMember) && <p className="step-hint">Hizmet ve personel seçince boş saatler burada görünür.</p>}
            {service && staffMember && (
              <>
                <p className="muted small">Saatler işletmenin saat dilimindedir ({timeZone}).</p>
                <SlotPicker
                  staffId={staffMember.id}
                  serviceId={service.id}
                  date={date}
                  onDateChange={(d) => select({ date: d, start: undefined }, true)}
                  selected={start}
                  onSelect={(s) => select({ start: s }, true)}
                  reloadKey={slotsVersion}
                />
              </>
            )}
          </Step>
        </div>

        <aside className="card summary-card" aria-labelledby="summary-title">
          <h2 id="summary-title">Özet</h2>
          <dl className="summary-list">
            <div>
              <dt>Hizmet</dt>
              <dd>{service?.name ?? <span className="muted">Seçilmedi</span>}</dd>
            </div>
            <div>
              <dt>Personel</dt>
              <dd>{staffMember?.fullName ?? <span className="muted">Seçilmedi</span>}</dd>
            </div>
            <div>
              <dt>Saat</dt>
              <dd>{start && end ? formatRange(start, end, timeZone) : <span className="muted">Seçilmedi</span>}</dd>
            </div>
          </dl>
          <p className="summary-price">
            <span>Ücret</span>
            <strong>{service ? formatPrice(service.price) : '—'}</strong>
          </p>

          {error !== undefined && <ErrorBox error={error} />}

          {!session && (
            <p className="summary-note">
              Onaylamak için <Link to={loginLink}>giriş yap</Link> ya da <Link to={registerLink}>kayıt ol</Link>.
              Seçimlerin korunur.
            </p>
          )}
          {session && session.user.role !== 'Customer' && (
            <p className="alert alert-info">Randevu almak için müşteri hesabıyla giriş yapmalısınız.</p>
          )}
          {session?.user.role === 'Customer' && (
            <div className="form">
              {ready && (
                <label>
                  Not (isteğe bağlı)
                  <textarea value={notes} maxLength={500} rows={2} onChange={(e) => setNotes(e.target.value)} />
                </label>
              )}
              <button
                type="button"
                className="button button-primary button-block"
                disabled={!ready || submitting}
                onClick={confirm}
              >
                {submitting ? 'Kaydediliyor…' : 'Randevuyu onayla'}
              </button>
              {!ready && <p className="muted small">Hizmet, personel ve saat seçince onaylayabilirsin.</p>}
            </div>
          )}
        </aside>
      </div>
    </Page>
  )
}

function Step({ n, title, done, children }: { n: number; title: string; done: boolean; children: ReactNode }) {
  return (
    <section className="card step" aria-labelledby={`step-${n}`}>
      <h2 id={`step-${n}`} className="step-title">
        <span className={`step-number${done ? ' step-number-done' : ''}`} aria-hidden="true">
          {done ? '✓' : n}
        </span>
        <span className="visually-hidden">Adım {n}: </span>
        {title}
      </h2>
      {children}
    </section>
  )
}
