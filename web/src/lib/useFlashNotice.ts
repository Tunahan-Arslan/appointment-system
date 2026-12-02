import { useEffect, useState } from 'react'
import { useLocation, useNavigate } from 'react-router'

/**
 * A one-time message passed with navigate(path, { state: { notice } }), e.g. "Randevunuz oluşturuldu.".
 * It is removed from the history entry, so a reload does not show it again.
 */
export function useFlashNotice() {
  const location = useLocation()
  const navigate = useNavigate()
  const [notice, setNotice] = useState<string | undefined>((location.state as { notice?: string } | null)?.notice)

  useEffect(() => {
    if (location.state) navigate(location.pathname + location.search, { replace: true, state: null })
  }, [location, navigate])

  return [notice, setNotice] as const
}
