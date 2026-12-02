// Client-side checks that mirror the API's rules, so users get Turkish messages per field.
// The API validates again; these only save a round trip.

const e164 = /^\+[1-9]\d{7,14}$/

/** Accepts "0555 123 45 67" and turns it into "+905551234567"; other input is only stripped of spaces. */
export function normalizePhone(value: string) {
  const compact = value.replace(/[\s()-]/g, '')
  return /^0\d{10}$/.test(compact) ? `+9${compact}` : compact
}

export function phoneError(value: string): string | undefined {
  if (value && !e164.test(normalizePhone(value))) return 'Telefonu 05551234567 veya +905551234567 biçiminde girin.'
}

export function nameError(value: string): string | undefined {
  if (value.trim().length < 2) return 'En az 2 karakter girin.'
  if (value.trim().length > 100) return 'En fazla 100 karakter girilebilir.'
}

export function emailError(value: string): string | undefined {
  if (!/^\S+@\S+\.\S+$/.test(value.trim())) return 'Geçerli bir e-posta adresi girin.'
}

export function passwordError(value: string): string | undefined {
  if (value.length < 8) return 'Şifre en az 8 karakter olmalı.'
  if (value.length > 128) return 'Şifre en fazla 128 karakter olabilir.'
}

/** Removes undefined entries, so `Object.keys(errors).length` tells whether the form is valid. */
export function compact<T extends Record<string, string | undefined>>(errors: T): Partial<T> {
  return Object.fromEntries(Object.entries(errors).filter(([, v]) => v !== undefined)) as Partial<T>
}
