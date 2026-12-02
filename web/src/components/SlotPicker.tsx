import { api } from '../api/endpoints'
import { useBusiness } from '../business/useBusiness'
import { addDays, formatDay, formatTime, todayIn } from '../lib/format'
import { useLoad } from '../lib/useLoad'
import { Empty, ErrorBox, Loading } from './Status'

interface Props {
  staffId: number
  serviceId: number
  date: string
  onDateChange: (date: string) => void
  selected: string | null
  onSelect: (start: string) => void
  /** Change this number to load the slots again (e.g. after a 409). */
  reloadKey?: number
}

/** Date navigation and the free start times of one staff member for one service. */
export function SlotPicker({ staffId, serviceId, date, onDateChange, selected, onSelect, reloadKey = 0 }: Props) {
  const { timeZone } = useBusiness()
  const today = todayIn(timeZone)
  const slots = useLoad(
    (signal) => api.availability(staffId, serviceId, date, signal),
    `availability:${staffId}:${serviceId}:${date}:${reloadKey}`,
  )

  return (
    <div className="slot-picker">
      <div className="date-nav">
        <button
          type="button"
          className="button button-small"
          disabled={date <= today}
          onClick={() => onDateChange(addDays(date, -1))}
          aria-label="Önceki gün"
        >
          ‹
        </button>
        <label className="date-field">
          <span className="visually-hidden">Tarih</span>
          <input
            type="date"
            value={date}
            min={today}
            onChange={(e) => e.target.value && onDateChange(e.target.value < today ? today : e.target.value)}
          />
        </label>
        <button
          type="button"
          className="button button-small"
          onClick={() => onDateChange(addDays(date, 1))}
          aria-label="Sonraki gün"
        >
          ›
        </button>
      </div>
      <p className="muted">{formatDay(date)}</p>

      {slots.loading && <Loading text="Müsait saatler yükleniyor…" />}
      {slots.error !== undefined && <ErrorBox error={slots.error} onRetry={slots.reload} />}
      {slots.data && slots.data.slots.length === 0 && (
        <Empty>Bu gün için boş saat yok. Başka bir gün seçin.</Empty>
      )}
      {slots.data && slots.data.slots.length > 0 && (
        <div className="slots" role="group" aria-label="Müsait saatler">
          {slots.data.slots.map((slot) => (
            <button
              key={slot.start}
              type="button"
              className={`slot${slot.start === selected ? ' selected' : ''}`}
              aria-pressed={slot.start === selected}
              onClick={() => onSelect(slot.start)}
            >
              {formatTime(slot.start, timeZone)}
            </button>
          ))}
        </div>
      )}
    </div>
  )
}
