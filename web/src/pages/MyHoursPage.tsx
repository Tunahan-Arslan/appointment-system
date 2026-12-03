import { useAuth } from '../auth/useAuth'
import { Empty } from '../components/Status'
import { WorkingHoursEditor } from '../components/WorkingHoursEditor'
import { Page } from '../components/Page'

/** A staff member edits their own weekly schedule (the API allows only their own). */
export function MyHoursPage() {
  const { session } = useAuth()
  const staffId = session?.user.staffId

  return (
    <Page title="Çalışma saatlerim">
      <section className="card">
        {staffId ? <WorkingHoursEditor staffId={staffId} /> : <Empty>Hesabınıza bağlı bir personel kaydı yok.</Empty>}
      </section>
    </Page>
  )
}
