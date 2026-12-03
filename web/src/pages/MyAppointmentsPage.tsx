import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../api/endpoints'
import { AppointmentItem } from '../components/AppointmentItem'
import { Empty, ErrorBox, Loading, Notice } from '../components/Status'
import { isUpcoming } from '../lib/appointments'
import { useFlashNotice } from '../lib/useFlashNotice'
import { useLoad } from '../lib/useLoad'
import { Page } from '../components/Page'

/** The customer's own appointments. */
export function MyAppointmentsPage() {
  const [notice, setNotice, celebrate] = useFlashNotice()
  const appointments = useLoad((signal) => api.appointments({}, signal), 'appointments')

  // "Now" is taken when the page opens; the API checks the real time on every change anyway.
  const [now] = useState(Date.now)
  const upcoming = appointments.data?.filter((a) => isUpcoming(a, now)) ?? []
  const past = appointments.data?.filter((a) => !isUpcoming(a, now)).reverse() ?? []

  return (
    <Page title="Randevularım">
      {notice && <Notice celebrate={celebrate}>{notice}</Notice>}
      {appointments.loading && !appointments.data && <Loading />}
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
                    rescheduleTo={`/appointments/${a.id}/reschedule`}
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
    </Page>
  )
}
