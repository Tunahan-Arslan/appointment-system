import { createContext, useContext } from 'react'
import type { BusinessInfo } from '../api/types'

export const BusinessContext = createContext<BusinessInfo | null>(null)

/** Business settings from GET /api/business, e.g. the time zone all times are shown in. */
export function useBusiness(): BusinessInfo {
  const business = useContext(BusinessContext)
  if (!business) throw new Error('useBusiness must be used inside <BusinessProvider>.')
  return business
}
