import { Link } from 'react-router'

export function NotFoundPage() {
  return (
    <section className="card narrow">
      <h1>Sayfa bulunamadı</h1>
      <p>
        <Link to="/">Ana sayfaya dönün</Link>.
      </p>
    </section>
  )
}
