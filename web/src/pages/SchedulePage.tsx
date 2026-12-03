import { useState } from 'react'
import { useSearchParams } from 'react-router'
import { api } from '../api/endpoints'
import { useAuth } from '../auth/useAuth'
import { useBusiness } from '../business/useBusiness'
import { AppointmentItem } from '../components/AppointmentItem'
import { Empty, ErrorBox, Loading, Notice } from '../components/Status'
import { groupByDay, isUpcoming } from '../lib/appointments'
import { dateIn, formatDay } from '../lib/format'
import { useFlashNotice } from '../lib/useFlashNotice'
import { useLoad } from '../lib/useLoad'
import { Page } from '../components/Page'

/**
 * Appointments for staff (their own; the API filters by the token) and admins (all, or one staff member).
 * Shows upcoming appointments grouped by day; past and cancelled ones on request.
 */
export function SchedulePage() {
  const { session } = useAuth()
  const { timeZone } = useBusiness()
  const isAdmin = session?.user.role === 'Admin'
  const [params, setParams] = useSearchParams()
  const staffId = isAdmin ? Number(params.get('staff')) || undefined : undefined
  const showPast = params.get('past') === '1'
  const [notice, setNotice] = useFlashNotice()

  const [now] = useState(Date.now)
  // Without "past", ask the API only for appointments that have not ended yet.
  const from = showPast ? undefined : new Date(now).toISOString()
  const appointments = useLoad(
    (signal) => api.appointments({ staffId, from }, signal),
    `schedule:${staffId}:${showPast}`,
  )
  const staff = useLoad(isAdmin ? (signal) => api.staff({ includeInactive: true }, signal) : null, 'staff:all')

  const setParam = (key: string, value: string | undefined) =>
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev)
        if (value) next.set(key, value)
        else next.delete(key)
        return next
      },
      { replace: true },
    )

  const upcoming = appointments.data?.filter((a) => isUpcoming(a, now)) ?? []
  const others = appointments.data?.filter((a) => !isUpcoming(a, now)).reverse() ?? []
  const onCancelled = () => {
    setNotice('Randevu iptal edildi.')
    appointments.reload()
  }

  return (
    <Page title={isAdmin ? 'Randevular' : 'Randevularım'} width="wide">

      <div className="filters">
        {isAdmin && (
          <label>
            Personel
            <select value={staffId ?? ''} onChange={(e) => setParam('staff', e.target.value || undefined)}>
              <option value="">Tüm personel</option>
              {staff.data?.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.fullName}
                  {s.isActive ? '' : ' (pasif)'}
                </option>
              ))}
            </select>
          </label>
        )}
        <label className="checkbox">
          <input type="checkbox" checked={showPast} onChange={(e) => setParam('past', e.target.checked ? '1' : undefined)} />
          Geçmiş ve iptal edilenleri göster
        </label>
      </div>

      {notice && <Notice>{notice}</Notice>}
      {appointments.loading && !appointments.data && <Loading />}
      {appointments.error !== undefined && <ErrorBox error={appointments.error} onRetry={appointments.reload} />}

      {appointments.data && upcoming.length === 0 && <Empty>Yaklaşan randevu yok.</Empty>}
      {groupByDay(upcoming, (a) => dateIn(a.start, timeZone)).map(([day, items]) => (
        <section key={day}>
          <h2>{formatDay(day)}</h2>
          <ul className="list">
            {items.map((a) => (
              <AppointmentItem
                key={a.id}
                appointment={a}
                upcoming
                showCustomer
                showStaff={isAdmin}
                rescheduleTo={isAdmin ? `/appointments/${a.id}/reschedule` : undefined}
                onCancelled={onCancelled}
              />
            ))}
          </ul>
        </section>
      ))}

      {showPast && appointments.data && (
        <section>
          <h2>Geçmiş ve iptal edilen</h2>
          {others.length === 0 ? (
            <Empty>Geçmiş veya iptal edilmiş randevu yok.</Empty>
          ) : (
            <ul className="list">
              {others.map((a) => (
                <AppointmentItem key={a.id} appointment={a} upcoming={false} showCustomer showStaff={isAdmin} />
              ))}
            </ul>
          )}
        </section>
      )}
    </Page>
  )
}
