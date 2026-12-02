// Shapes of the API's JSON requests and responses (see docs/api.md).

export type Role = 'Admin' | 'Staff' | 'Customer'

export interface User {
  id: number
  fullName: string
  email: string
  phoneNumber: string | null
  role: Role
  staffId: number | null
}

export interface AuthResponse {
  accessToken: string
  expiresAt: string
  user: User
}

export interface RegisterRequest {
  fullName: string
  email: string
  password: string
  phoneNumber?: string
}

export interface BusinessInfo {
  timeZone: string
  slotIntervalMinutes: number
}

export interface Service {
  id: number
  name: string
  description: string | null
  durationMinutes: number
  price: number
  isActive: boolean
}

export interface StaffMember {
  id: number
  fullName: string
  title: string | null
  isActive: boolean
  services: { id: number; name: string }[]
}

export interface ServiceRequest {
  name: string
  description: string | null
  durationMinutes: number
  price: number
}

/** Admin view with contact details (GET /api/staff/{id}/details). */
export interface StaffDetails {
  id: number
  fullName: string
  email: string
  phoneNumber: string | null
  title: string | null
  isActive: boolean
  services: { id: number; name: string }[]
  /** Assignments to deactivated services: kept by the API and offered again when the service is reactivated. */
  inactiveServices: { id: number; name: string }[]
}

export interface StaffCreateRequest {
  fullName: string
  email: string
  password: string
  phoneNumber: string | null
  title: string | null
}

export interface StaffUpdateRequest {
  fullName: string
  phoneNumber: string | null
  title: string | null
  isActive: boolean
}

export type DayOfWeek = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday'

/** One shift in local business time; times as "09:00:00". */
export interface WorkingDay {
  dayOfWeek: DayOfWeek
  startTime: string
  endTime: string
}

export interface Slot {
  /** ISO 8601 with the business time zone's offset, e.g. 2026-12-10T09:00:00+03:00 */
  start: string
  end: string
}

export interface Availability {
  date: string
  timeZone: string
  /** The staff member's shift that day ("09:00:00"), or null on a day off. */
  shift: { start: string; end: string } | null
  slots: Slot[]
}

export type AppointmentStatus = 'Scheduled' | 'Cancelled'

export interface Appointment {
  id: number
  customerId: number
  customerName: string
  staffId: number
  staffName: string
  serviceId: number
  serviceName: string
  start: string
  end: string
  price: number
  status: AppointmentStatus
  notes: string | null
}
