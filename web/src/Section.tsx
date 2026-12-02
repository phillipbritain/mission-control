import type { ReactNode } from 'react'
import type { Loaded } from './useLoad'

/** One section of a status page: its heading, then its content once loaded, or why it couldn't be. */
export function Section<T>({ title, loaded, children, actions }: {
  title: string
  loaded: Loaded<T>
  children: (value: T) => ReactNode
  actions?: ReactNode
}) {
  return (
    <section className="section">
      <h2>{title}</h2>
      {actions}
      {loaded.state === 'loading' && <p className="muted">Loading…</p>}
      {loaded.state === 'failed' && <p role="alert" className="failed">{loaded.message}</p>}
      {loaded.state === 'loaded' && children(loaded.value)}
    </section>
  )
}
