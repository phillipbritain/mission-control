import { useEffect, useState } from 'react'
import { loadProjects, type Project } from './projects'

type Loaded = { state: 'loading' } | { state: 'failed'; message: string } | { state: 'loaded'; projects: Project[] }

/** Mission Control: every project, each linking to its GitHub repository and live site. */
export default function App() {
  const [loaded, setLoaded] = useState<Loaded>({ state: 'loading' })

  useEffect(() => {
    loadProjects().then(
      (projects) => setLoaded({ state: 'loaded', projects }),
      (error: unknown) => setLoaded({ state: 'failed', message: String(error) }),
    )
  }, [])

  return (
    <main>
      <h1>Mission Control</h1>
      {loaded.state === 'loading' && <p>Loading…</p>}
      {loaded.state === 'failed' && <p role="alert">{loaded.message}</p>}
      {loaded.state === 'loaded' && (
        <ul className="projects">
          {loaded.projects.map((project) => (
            <li key={project.name}>
              <h2>{project.name}</h2>
              <a href={project.siteUrl}>Site</a> ·{' '}
              <a href={`https://github.com/${project.gitHubRepository}`}>GitHub</a>
            </li>
          ))}
        </ul>
      )}
    </main>
  )
}
