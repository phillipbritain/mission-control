import { loadProjects, projectNameFromPath, statusPagePath } from './projects'
import { StatusPage } from './StatusPage'
import { useLoad } from './useLoad'

/** Mission Control: every project, or one project's status page when the address names it. */
export default function App() {
  const projects = useLoad('projects', () => loadProjects())
  const name = projectNameFromPath(window.location.pathname)

  if (projects.state === 'loading') return <main><p className="muted">Loading…</p></main>
  if (projects.state === 'failed') return <main><p role="alert" className="failed">{projects.message}</p></main>

  const project = name && projects.value.find((candidate) => candidate.name.toLowerCase() === name.toLowerCase())
  if (name && !project)
    return (
      <main>
        <p role="alert" className="failed">No project is named {name}.</p>
        <a href="/">Mission Control</a>
      </main>
    )

  return (
    <main>
      {project ? (
        <StatusPage project={project} />
      ) : (
        <>
          <h1>Mission Control</h1>
          <ul className="rows">
            {projects.value.map((candidate) => (
              <li key={candidate.name}>
                <a href={statusPagePath(candidate)}>{candidate.name}</a>
              </li>
            ))}
          </ul>
        </>
      )}
    </main>
  )
}
