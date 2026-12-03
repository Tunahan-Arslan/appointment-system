import { useEffect, useState } from 'react'
import { useLocation, useNavigate } from 'react-router'

interface FlashState {
  notice?: string
  /** Show the one-time celebration (after a booking). */
  celebrate?: boolean
}

/**
 * A one-time message passed with navigate(path, { state: { notice, celebrate? } }), e.g. after booking.
 * It is removed from the history entry, so a reload does not show it again.
 * `celebrate` is true only for the message that came with the navigation, not for later ones.
 */
export function useFlashNotice() {
  const location = useLocation()
  const navigate = useNavigate()
  const [flash, setFlash] = useState<FlashState>(() => (location.state as FlashState | null) ?? {})

  useEffect(() => {
    if (location.state) navigate(location.pathname + location.search, { replace: true, state: null })
  }, [location, navigate])

  const setNotice = (notice: string | undefined) => setFlash({ notice })
  return [flash.notice, setNotice, flash.celebrate === true] as const
}
