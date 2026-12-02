import { formatDay } from '../lib/format'
import { ApiError } from './http'

// The API's messages are in English. The UI shows Turkish text: known messages are translated here,
// everything else falls back to one message per status code.

const known: Record<string, string> = {
  'This time slot is no longer available.':
    'Bu saat az önce başka biri tarafından alındı. Lütfen başka bir saat seçin.',
  'The customer already has an appointment at this time.': 'Bu saatte başka bir randevunuz var.',
  'Only scheduled appointments can be changed.': 'Bu randevu iptal edilmiş; değiştirilemez.',
  'Appointments that have already started cannot be changed.': 'Başlamış bir randevu değiştirilemez.',
  'The appointment was changed by another request. Please reload it.':
    'Randevu bu sırada başka bir işlemle değişti. Sayfayı yenileyip tekrar deneyin.',
  'Email is already registered.': 'Bu e-posta adresiyle kayıtlı bir hesap zaten var.',
  'Invalid email or password.': 'E-posta veya şifre hatalı.',
  'This staff member does not offer the selected service.': 'Seçilen personel bu hizmeti vermiyor.',
  'Staff member not found or inactive.': 'Personel bulunamadı veya artık çalışmıyor.',
  'Staff member not found or does not offer this service.': 'Personel bulunamadı veya bu hizmeti vermiyor.',
  'Unknown or inactive service.': 'Hizmet bulunamadı veya artık sunulmuyor.',
  'Service not found.': 'Hizmet bulunamadı.',
  // Admin and staff screens
  'Service name already exists.': 'Bu adla bir hizmet zaten var.',
  'Invalid duration.': 'Süre 5 dakikanın katı olmalı.',
  'Invalid working hours.':
    'Çalışma saatleri geçersiz: bitiş başlangıçtan sonra olmalı ve saatler 5 dakikalık adımlarla girilmeli.',
  'Working hours were changed by another request. Please try again.':
    'Çalışma saatleri bu sırada başka biri tarafından değiştirildi. Sayfayı yenileyip tekrar deneyin.',
  'Staff members can only change their own working hours.': 'Yalnızca kendi çalışma saatlerinizi değiştirebilirsiniz.',
}

/** Messages that need data from the English detail (numbers, appointment lists). */
const withDetail: Record<string, (detail: string) => string> = {
  // Detail: "3 scheduled appointment(s) have not ended yet. ..."
  'Staff member has upcoming appointments.': (detail) => {
    const count = /^\d+/.exec(detail)?.[0]
    return `Personelin ${count ? `${count} ` : ''}yaklaşan randevusu var. Pasifleştirmeden önce bu randevuları iptal edin veya erteleyin.`
  },
  // Detail lists up to 10 appointments as "#12 2026-12-10 16:30" (business time) → "10 Aralık 2026 Perşembe 16:30".
  'Upcoming appointments fall outside the new working hours.': (detail) => {
    const items = [...detail.matchAll(/#\d+ (\d{4}-\d{2}-\d{2}) (\d{2}:\d{2})/g)].map(
      ([, date, time]) => `${formatDay(date)} ${time}`,
    )
    const count = /^\d+/.exec(detail)?.[0]
    return (
      `${count ?? 'Bazı'} yaklaşan randevu yeni çalışma saatlerinin dışında kalıyor` +
      (items.length ? `: ${items.join('; ')}` : '') +
      '. Önce bu randevuları iptal edin veya erteleyin; çalışma saatleri değiştirilmedi.'
    )
  },
}

/** Details of "Invalid appointment time." (see SlotCalculator.CheckBookingTime in the API). */
function appointmentTimeMessage(detail = '') {
  if (detail.includes('future')) return 'Geçmiş bir saate randevu alınamaz.'
  if (detail.includes('does not work')) return 'Personel bu gün çalışmıyor.'
  if (detail.includes('working hours')) return 'Seçilen saat çalışma saatlerinin dışında.'
  if (detail.includes('grid')) return 'Geçersiz başlangıç saati. Lütfen listeden bir saat seçin.'
  return 'Seçilen saat geçersiz.'
}

export function errorMessage(error: unknown): string {
  if (!(error instanceof ApiError)) return 'Beklenmeyen bir hata oluştu.'
  if (error.title === 'Invalid appointment time.') return appointmentTimeMessage(error.detail)
  if (error.title && known[error.title]) return known[error.title]
  if (error.title && withDetail[error.title]) return withDetail[error.title](error.detail ?? '')

  switch (error.status) {
    case 0: // network error
    case 502: // a proxy (Vite in development) could not reach the API
    case 504:
      return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edip tekrar deneyin.'
    case 400:
      return 'Gönderilen bilgiler geçersiz. Lütfen alanları kontrol edin.'
    case 401:
      return 'Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.'
    case 403:
      return 'Bu işlem için yetkiniz yok.'
    case 404:
      return 'Aradığınız kayıt bulunamadı.'
    case 409:
      return 'İşlem başka bir değişiklikle çakıştı. Sayfayı yenileyip tekrar deneyin.'
    case 429:
      return `Çok fazla deneme yaptınız. ${error.retryAfter ?? 60} saniye sonra tekrar deneyin.`
    case 503:
      return 'Sistem şu anda yoğun; işleminiz kaydedilmedi. Birkaç saniye sonra tekrar deneyin.'
    default:
      return 'Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.'
  }
}
