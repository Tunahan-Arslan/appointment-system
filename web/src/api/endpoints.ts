import { request } from './http'
import type {
  Appointment,
  AuthResponse,
  Availability,
  BusinessInfo,
  RegisterRequest,
  Service,
  ServiceRequest,
  StaffCreateRequest,
  StaffDetails,
  StaffMember,
  StaffUpdateRequest,
  User,
  WorkingDay,
} from './types'

/** Builds a query string; undefined values are left out. */
function query(params: Record<string, string | number | boolean | undefined>) {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined) search.set(key, String(value))
  }
  return search.toString()
}

export const api = {
  business: (signal?: AbortSignal) => request<BusinessInfo>('/api/business', { signal }),

  // Auth
  login: (email: string, password: string) =>
    request<AuthResponse>('/api/auth/login', { method: 'POST', body: { email, password } }),
  register: (body: RegisterRequest) => request<User>('/api/auth/register', { method: 'POST', body }),

  // Services (includeInactive is honoured for admins only)
  services: (signal?: AbortSignal, includeInactive?: boolean) =>
    request<Service[]>(`/api/services?${query({ includeInactive })}`, { signal }),
  createService: (body: ServiceRequest) => request<Service>('/api/services', { method: 'POST', body }),
  updateService: (id: number, body: ServiceRequest & { isActive: boolean }) =>
    request<Service>(`/api/services/${id}`, { method: 'PUT', body }),
  deactivateService: (id: number) => request<void>(`/api/services/${id}`, { method: 'DELETE' }),

  // Staff
  staff: (params: { serviceId?: number; includeInactive?: boolean }, signal?: AbortSignal) =>
    request<StaffMember[]>(`/api/staff?${query(params)}`, { signal }),
  staffForService: (serviceId: number, signal?: AbortSignal) =>
    request<StaffMember[]>(`/api/staff?${query({ serviceId })}`, { signal }),
  staffDetails: (id: number, signal?: AbortSignal) => request<StaffDetails>(`/api/staff/${id}/details`, { signal }),
  createStaff: (body: StaffCreateRequest) => request<StaffMember>('/api/staff', { method: 'POST', body }),
  updateStaff: (id: number, body: StaffUpdateRequest) =>
    request<StaffMember>(`/api/staff/${id}`, { method: 'PUT', body }),
  deactivateStaff: (id: number) => request<void>(`/api/staff/${id}`, { method: 'DELETE' }),
  setStaffServices: (id: number, serviceIds: number[]) =>
    request<StaffMember>(`/api/staff/${id}/services`, { method: 'PUT', body: { serviceIds } }),
  workingHours: (staffId: number, signal?: AbortSignal) =>
    request<WorkingDay[]>(`/api/staff/${staffId}/working-hours`, { signal }),
  setWorkingHours: (staffId: number, days: WorkingDay[]) =>
    request<WorkingDay[]>(`/api/staff/${staffId}/working-hours`, { method: 'PUT', body: { days } }),

  /** `excludeAppointmentId`: when rescheduling, that appointment does not block slots. */
  availability: (staffId: number, serviceId: number, date: string, excludeAppointmentId?: number, signal?: AbortSignal) =>
    request<Availability>(`/api/availability?${query({ staffId, serviceId, date, excludeAppointmentId })}`, { signal }),

  // Appointments (the API returns only what the caller may see)
  appointments: (params: { staffId?: number; from?: string }, signal?: AbortSignal) =>
    request<Appointment[]>(`/api/appointments?${query(params)}`, { signal }),
  appointment: (id: number, signal?: AbortSignal) => request<Appointment>(`/api/appointments/${id}`, { signal }),
  book: (body: { staffId: number; serviceId: number; start: string; notes?: string }) =>
    request<Appointment>('/api/appointments', { method: 'POST', body }),
  cancel: (id: number) => request<Appointment>(`/api/appointments/${id}/cancel`, { method: 'POST' }),
  reschedule: (id: number, body: { start: string; staffId: number }) =>
    request<Appointment>(`/api/appointments/${id}/reschedule`, { method: 'POST', body }),
}
