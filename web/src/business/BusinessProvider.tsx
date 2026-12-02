import type { ReactNode } from 'react'
import { api } from '../api/endpoints'
import { ErrorBox, Loading } from '../components/Status'
import { useLoad } from '../lib/useLoad'
import { BusinessContext } from './useBusiness'

/** Loads the business settings once; nothing else is rendered until they are known. */
export function BusinessProvider({ children }: { children: ReactNode }) {
  const business = useLoad((signal) => api.business(signal), 'business')

  if (business.error) {
    return (
      <main className="container">
        <ErrorBox error={business.error} onRetry={business.reload} />
      </main>
    )
  }
  if (!business.data) {
    return (
      <main className="container">
        <Loading />
      </main>
    )
  }
  return <BusinessContext.Provider value={business.data}>{children}</BusinessContext.Provider>
}
