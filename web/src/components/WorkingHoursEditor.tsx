import { useState, type FormEvent } from 'react'
import { api } from '../api/endpoints'
import type { DayOfWeek, WorkingDay } from '../api/types'
import { useBusiness } from '../business/useBusiness'
import { useLoad } from '../lib/useLoad'
import { ErrorBox, Loading, Notice } from './Status'

// Monday first, as in Turkey.
const days: { day: DayOfWeek; label: string }[] = [
  { day: 'Monday', label: 'Pazartesi' },
  { day: 'Tuesday', label: 'Salı' },
  { day: 'Wednesday', label: 'Çarşamba' },
  { day: 'Thursday', label: 'Perşembe' },
  { day: 'Friday', label: 'Cuma' },
  { day: 'Saturday', label: 'Cumartesi' },
  { day: 'Sunday', label: 'Pazar' },
]

interface Row {
  working: boolean
  start: string // "09:00"
  end: string
}

/** Weekly schedule of one staff member: one shift per day (the API's rule), times in business time. */
export function WorkingHoursEditor({ staffId }: { staffId: number }) {
  const hours = useLoad((signal) => api.workingHours(staffId, signal), `hours:${staffId}`)

  if (hours.loading && !hours.data) return <Loading />
  if (hours.error !== undefined) return <ErrorBox error={hours.error} onRetry={hours.reload} />
  if (!hours.data) return null
  return <HoursForm staffId={staffId} saved={hours.data} />
}

function toRows(saved: WorkingDay[]): Record<DayOfWeek, Row> {
  const rows = {} as Record<DayOfWeek, Row>
  for (const { day } of days) {
    const shift = saved.find((d) => d.dayOfWeek === day)
    rows[day] = shift
      ? { working: true, start: shift.startTime.slice(0, 5), end: shift.endTime.slice(0, 5) }
      : { working: false, start: '09:00', end: '18:00' }
  }
  return rows
}

function HoursForm({ staffId, saved }: { staffId: number; saved: WorkingDay[] }) {
  const { timeZone } = useBusiness()
  const [rows, setRows] = useState(() => toRows(saved))
  const [invalid, setInvalid] = useState<DayOfWeek[]>([])
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<unknown>()
  const [notice, setNotice] = useState<string>()

  const update = (day: DayOfWeek, change: Partial<Row>) => {
    setRows((r) => ({ ...r, [day]: { ...r[day], ...change } }))
    setNotice(undefined)
  }

  async function save(e: FormEvent) {
    e.preventDefault()
    // Same checks as the API (WorkingHoursValidator), so the user sees which day is wrong.
    const wrong = days
      .map(({ day }) => day)
      .filter((day) => {
        const r = rows[day]
        const step = (t: string) => Number(t.slice(3, 5)) % 5 === 0
        return r.working && (!r.start || !r.end || r.end <= r.start || !step(r.start) || !step(r.end))
      })
    setInvalid(wrong)
    if (wrong.length > 0) return

    setSaving(true)
    setError(undefined)
    setNotice(undefined)
    try {
      const body = days
        .filter(({ day }) => rows[day].working)
        .map(({ day }) => ({ dayOfWeek: day, startTime: `${rows[day].start}:00`, endTime: `${rows[day].end}:00` }))
      setRows(toRows(await api.setWorkingHours(staffId, body)))
      setNotice('Çalışma saatleri kaydedildi.')
    } catch (err) {
      setError(err)
    } finally {
      setSaving(false)
    }
  }

  return (
    <form onSubmit={save} noValidate>
      <p className="muted">
        Saatler işletmenin saat dilimindedir ({timeZone}). Günde bir vardiya; 5 dakikalık adımlar.
      </p>
      <div className="hours">
        {days.map(({ day, label }) => {
          const r = rows[day]
          const wrong = invalid.includes(day)
          return (
            <div key={day} className={`hours-row${wrong ? ' hours-row-invalid' : ''}`}>
              <label className="checkbox">
                <input type="checkbox" checked={r.working} onChange={(e) => update(day, { working: e.target.checked })} />
                {label}
              </label>
              {r.working ? (
                <span className="hours-times">
                  <input
                    type="time"
                    step={300}
                    value={r.start}
                    aria-label={`${label} başlangıç`}
                    aria-invalid={wrong || undefined}
                    onChange={(e) => update(day, { start: e.target.value })}
                  />
                  <span aria-hidden="true">–</span>
                  <input
                    type="time"
                    step={300}
                    value={r.end}
                    aria-label={`${label} bitiş`}
                    aria-invalid={wrong || undefined}
                    onChange={(e) => update(day, { end: e.target.value })}
                  />
                </span>
              ) : (
                <span className="muted">Çalışmıyor</span>
              )}
            </div>
          )
        })}
      </div>
      {invalid.length > 0 && (
        <p className="field-error">
          İşaretli günlerde bitiş saati başlangıçtan sonra olmalı ve dakikalar 5'in katı olmalı.
        </p>
      )}
      {notice && <Notice>{notice}</Notice>}
      {error !== undefined && <ErrorBox error={error} />}
      <button type="submit" className="button button-primary" disabled={saving}>
        {saving ? 'Kaydediliyor…' : 'Çalışma saatlerini kaydet'}
      </button>
    </form>
  )
}
