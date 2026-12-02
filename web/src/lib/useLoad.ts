import { useEffect, useRef, useState } from 'react'

export interface LoadState<T> {
  data?: T
  error?: unknown
  /** True while a request runs. After reload() the previous data stays visible meanwhile. */
  loading: boolean
  reload: () => void
}

/**
 * Loads data and loads it again whenever `key` changes (e.g. "availability:3:7:2026-12-10").
 * The previous request is cancelled. Pass `null` as `load` to load nothing, e.g. while a required
 * selection is missing.
 */
export function useLoad<T>(load: ((signal: AbortSignal) => Promise<T>) | null, key: string): LoadState<T> {
  const [version, setVersion] = useState(0)
  const [result, setResult] = useState<{ key: string; requestKey: string; data?: T; error?: unknown }>()

  // Keep the latest function without restarting the request on every render.
  const loadRef = useRef(load)
  useEffect(() => {
    loadRef.current = load
  })

  const requestKey = load ? `${key}#${version}` : null

  useEffect(() => {
    const run = loadRef.current
    if (requestKey === null || !run) return
    const controller = new AbortController()
    run(controller.signal).then(
      (data) => !controller.signal.aborted && setResult({ key, requestKey, data }),
      (error) => !controller.signal.aborted && setResult({ key, requestKey, error }),
    )
    return () => controller.abort()
    // `key` is part of `requestKey`.
  }, [requestKey]) // eslint-disable-line react-hooks/exhaustive-deps

  if (requestKey === null) return { loading: false, reload: () => {} }
  if (result?.requestKey === requestKey) {
    return { data: result.data, error: result.error, loading: false, reload: () => setVersion((v) => v + 1) }
  }
  // Reloading the same key keeps showing the previous data; a new key starts empty.
  const stale = result?.key === key ? result.data : undefined
  return { data: stale, loading: true, reload: () => setVersion((v) => v + 1) }
}
