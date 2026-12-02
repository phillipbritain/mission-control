import { useEffect, useState } from 'react'

export type Loaded<T> = { state: 'loading' } | { state: 'failed'; message: string } | { state: 'loaded'; value: T }

/** Loads a value once per key, starting again whenever the key changes. */
export function useLoad<T>(key: string, load: () => Promise<T>): Loaded<T> {
  const [loaded, setLoaded] = useState<{ key: string; result: Loaded<T> }>({ key, result: { state: 'loading' } })

  useEffect(() => {
    let current = true
    load().then(
      (value) => current && setLoaded({ key, result: { state: 'loaded', value } }),
      (error: unknown) =>
        current && setLoaded({ key, result: { state: 'failed', message: error instanceof Error ? error.message : String(error) } }),
    )
    return () => {
      current = false
    }
    // The key stands for everything the load depends on.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  return loaded.key === key ? loaded.result : { state: 'loading' }
}
