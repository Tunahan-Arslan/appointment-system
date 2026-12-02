import type { Appointment } from '../api/types'

/** Scheduled and not started yet: can still be cancelled or rescheduled. */
export const isUpcoming = (a: Appointment, now: number) => a.status === 'Scheduled' && Date.parse(a.start) > now

/** Groups appointments by their local date (YYYY-MM-DD), keeping the order. */
export function groupByDay(appointments: Appointment[], dayOf: (a: Appointment) => string) {
  const groups = new Map<string, Appointment[]>()
  for (const a of appointments) {
    const day = dayOf(a)
    groups.set(day, [...(groups.get(day) ?? []), a])
  }
  return [...groups.entries()]
}
