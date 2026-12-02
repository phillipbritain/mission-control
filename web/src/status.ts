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

export interface MetricSummary {
  average: number
  max: number
  limit: number | null
}

export interface ReplicaSummary {
  average: number
  max: number
  minConfigured: number | null
  maxConfigured: number | null
}

export interface DailyTelemetry {
  date: string
  gb: number
  percentOfCap: number | null
}

export interface TelemetryUsage {
  monthToDateGb: number
  freeAllowanceGb: number
  dailyCapGb: number | null
  days: DailyTelemetry[]
  peakDayGb: number
  peakPercentOfCap: number | null
}

export interface ProjectUsage {
  rangeDays: number
  cpu: MetricSummary | null
  memory: MetricSummary | null
  replicas: ReplicaSummary | null
  telemetry: TelemetryUsage | null
  problems: string[]
}

export interface ProjectCosts {
  monthToDate: number
  estimatedMonth: number
  currency: string
  estimateSource: string
  periodStart: string
  periodEnd: string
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
export const loadUsage = (project: string) => getJson<ProjectUsage>(`${base(project)}/usage`)
export const loadCosts = (project: string) => getJson<ProjectCosts>(`${base(project)}/costs`)
export const searchLogs = (project: string, search: LogSearch) => getJson<LogLine[]>(logsPath(project, search))

/** Formats a currency amount (e.g. $2.68); falls back cleanly for non-ISO codes. */
export function formatCurrency(amount: number, currency: string): string {
  try {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency }).format(amount)
  } catch {
    return `${amount.toFixed(2)} ${currency}`
  }
}

/** Formats telemetry volume in GB, switching to MB for small amounts so tiny values don't round to 0.00 GB. */
export function formatTelemetryGb(gb: number): string {
  if (gb === 0) return '0 MB'
  if (gb < 0.01) return `${(gb * 1000).toFixed(2)} MB`
  return `${gb.toFixed(2)} GB`
}

/** The address of a log search; no text means every line. */
export function logsPath(project: string, search: LogSearch): string {
  const query = new URLSearchParams({ severity: String(search.minimumSeverity), range: search.range })
  const text = search.text.trim()
  if (text) query.set('search', text)
  return `${base(project)}/logs?${query}`
}
