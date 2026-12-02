import { request } from './http'
import type {
  Appointment,
  AuthResponse,
  Availability,
  BusinessInfo,
  RegisterRequest,
  Service,
  StaffMember,
  User,
} from './types'

function query(params: Record<string, string | number>) {
  return new URLSearchParams(Object.entries(params).map(([key, value]) => [key, String(value)])).toString()
}

export const api = {
  business: (signal?: AbortSignal) => request<BusinessInfo>('/api/business', { signal }),

  login: (email: string, password: string) =>
    request<AuthResponse>('/api/auth/login', { method: 'POST', body: { email, password } }),
  register: (body: RegisterRequest) => request<User>('/api/auth/register', { method: 'POST', body }),

  services: (signal?: AbortSignal) => request<Service[]>('/api/services', { signal }),
  staffForService: (serviceId: number, signal?: AbortSignal) =>
    request<StaffMember[]>(`/api/staff?${query({ serviceId })}`, { signal }),

  availability: (staffId: number, serviceId: number, date: string, signal?: AbortSignal) =>
    request<Availability>(`/api/availability?${query({ staffId, serviceId, date })}`, { signal }),

  myAppointments: (signal?: AbortSignal) => request<Appointment[]>('/api/appointments', { signal }),
  appointment: (id: number, signal?: AbortSignal) => request<Appointment>(`/api/appointments/${id}`, { signal }),
  book: (body: { staffId: number; serviceId: number; start: string; notes?: string }) =>
    request<Appointment>('/api/appointments', { method: 'POST', body }),
  cancel: (id: number) => request<Appointment>(`/api/appointments/${id}/cancel`, { method: 'POST' }),
  reschedule: (id: number, body: { start: string; staffId: number }) =>
    request<Appointment>(`/api/appointments/${id}/reschedule`, { method: 'POST', body }),
}
