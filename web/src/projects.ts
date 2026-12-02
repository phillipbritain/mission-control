/** A project Mission Control shows, as the server's /api/projects lists it (projects.json). */
export interface Project {
  name: string
  gitHubRepository: string
  siteUrl: string
  resourceGroup: string
  containerApp: string
  appInsights: string
}

/** The projects, in projects.json's order; throws when the server doesn't answer with them. */
export async function loadProjects(fetchFrom: typeof fetch = fetch): Promise<Project[]> {
  const response = await fetchFrom('/api/projects')
  if (!response.ok) throw new Error(`The project list failed: ${response.status} ${response.statusText}`)
  return (await response.json()) as Project[]
}
