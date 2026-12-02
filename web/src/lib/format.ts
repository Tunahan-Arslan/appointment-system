// Dates and times are always shown in the business time zone (from GET /api/business),
// not in the browser's own zone. Date-only values are "YYYY-MM-DD" strings in that zone.

const locale = 'tr-TR'

/** Today's date in the given time zone, as YYYY-MM-DD. */
export function todayIn(timeZone: string): string {
  return dateIn(new Date().toISOString(), timeZone)
}

/** The local date (YYYY-MM-DD) of an instant in the given time zone. */
export function dateIn(iso: string, timeZone: string): string {
  // en-CA formats dates as YYYY-MM-DD.
  return new Intl.DateTimeFormat('en-CA', { timeZone, year: 'numeric', month: '2-digit', day: '2-digit' }).format(
    new Date(iso),
  )
}

export function addDays(date: string, days: number): string {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

/** "10 Aralık 2026 Perşembe" for a YYYY-MM-DD date. */
export function formatDay(date: string): string {
  return new Intl.DateTimeFormat(locale, {
    timeZone: 'UTC',
    weekday: 'long',
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  }).format(new Date(`${date}T12:00:00Z`))
}

/** "09:30" in the given time zone. */
export function formatTime(iso: string, timeZone: string): string {
  return new Intl.DateTimeFormat(locale, { timeZone, hour: '2-digit', minute: '2-digit' }).format(new Date(iso))
}

/** "10 Aralık 2026 Perşembe, 09:30–10:15" */
export function formatRange(start: string, end: string, timeZone: string): string {
  return `${formatDay(dateIn(start, timeZone))}, ${formatTime(start, timeZone)}–${formatTime(end, timeZone)}`
}

/** The API has no currency setting; prices are shown in Turkish lira. */
export function formatPrice(price: number): string {
  return new Intl.NumberFormat(locale, { style: 'currency', currency: 'TRY' }).format(price)
}

export function formatDuration(minutes: number): string {
  const hours = Math.floor(minutes / 60)
  const rest = minutes % 60
  if (hours === 0) return `${rest} dk`
  return rest === 0 ? `${hours} sa` : `${hours} sa ${rest} dk`
}
