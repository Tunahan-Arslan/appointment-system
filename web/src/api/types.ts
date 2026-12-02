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

export interface Slot {
  /** ISO 8601 with the business time zone's offset, e.g. 2026-12-10T09:00:00+03:00 */
  start: string
  end: string
}

export interface Availability {
  date: string
  timeZone: string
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
