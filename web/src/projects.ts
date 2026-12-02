import { getJson } from './api'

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
export function loadProjects(fetchFrom: typeof fetch = fetch): Promise<Project[]> {
  return getJson<Project[]>('/api/projects', fetchFrom)
}

/** The address of a project's status page. */
export function statusPagePath(project: Pick<Project, 'name'>): string {
  return `/projects/${encodeURIComponent(project.name)}`
}

/** The project whose status page the address is, if it is one. */
export function projectNameFromPath(path: string): string | undefined {
  const match = /^\/projects\/([^/]+)\/?$/.exec(path)
  return match ? decodeURIComponent(match[1]) : undefined
}
