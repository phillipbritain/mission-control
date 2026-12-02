import { getJson } from './api'

export interface Revision {
  name: string
  image: string | null
  runningState: string | null
  healthState: string | null
  createdOn: string | null
}

export interface SiteStatus {
  up: boolean
  httpStatus: number | null
  problem: string | null
  revision: Revision | null
}

/** One kind of exception thrown in the last seven days; a crash is one logged as Critical. */
export interface ProjectException {
  problemId: string
  exceptionType: string
  message: string
  count: number
  firstSeen: string
  lastSeen: string
  crash: boolean
}

export interface LogLine {
  time: string
  severity: number
  category: string
  message: string
}

export interface DependabotPullRequest {
  number: number
  title: string
  url: string
  createdAt: string
}

export interface SecurityAlert {
  number: number
  package: string
  ecosystem: string
  severity: string
  summary: string
  url: string
  createdAt: string
}

export interface ProjectPackages {
  pullRequests: DependabotPullRequest[]
  securityAlerts: SecurityAlert[]
}

/** App Insights' severity levels, by number. */
export const severities = ['Verbose', 'Information', 'Warning', 'Error', 'Critical'] as const

/** The time ranges a log search can cover, as the server names them. */
export const logRanges = ['1h', '24h', '7d', '30d'] as const
export type LogRange = (typeof logRanges)[number]

export interface LogSearch {
  text: string
  minimumSeverity: number
  range: LogRange
}

const base = (project: string) => `/api/projects/${encodeURIComponent(project)}`

export const loadSite = (project: string) => getJson<SiteStatus>(`${base(project)}/site`)
export const loadExceptions = (project: string) => getJson<ProjectException[]>(`${base(project)}/exceptions`)
export const loadPackages = (project: string) => getJson<ProjectPackages>(`${base(project)}/packages`)
export const searchLogs = (project: string, search: LogSearch) => getJson<LogLine[]>(logsPath(project, search))

/** The address of a log search; no text means every line. */
export function logsPath(project: string, search: LogSearch): string {
  const query = new URLSearchParams({ severity: String(search.minimumSeverity), range: search.range })
  const text = search.text.trim()
  if (text) query.set('search', text)
  return `${base(project)}/logs?${query}`
}
