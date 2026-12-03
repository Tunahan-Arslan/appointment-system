import { Link } from 'react-router'
import { Page } from '../components/Page'
import { Empty } from '../components/Status'

export function NotFoundPage() {
  return (
    <Page title="Sayfa bulunamadı" width="narrow">
      <Empty>
        Aradığınız sayfa yok. <Link to="/">Ana sayfaya dönün</Link>.
      </Empty>
    </Page>
  )
}
