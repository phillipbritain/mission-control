import { getJson } from './api'

/** The time periods the Viewers section offers, as the server names them. */
export const viewerPeriods = ['24h', '7d', '30d'] as const
export type ViewerPeriod = (typeof viewerPeriods)[number]

export const viewerPeriodLabels: Record<ViewerPeriod, string> = {
  '24h': 'Day (24h)',
  '7d': 'Week (7d)',
  '30d': 'Month (30d)',
}

export interface PageViewBucket {
  bucket: string
  views: number
}

export interface ViewerLocation {
  city: string
  state: string
  country: string
  views: number
  longitude: number | null
  latitude: number | null
}

export interface ProjectViewers {
  period: ViewerPeriod
  totalViews: number
  uniqueViewers: number
  returningViewers: number
  pageViews: PageViewBucket[]
  locations: ViewerLocation[]
}

export interface CountrySummary {
  country: string
  views: number
}

export interface HeatMapFeatureCollection {
  type: 'FeatureCollection'
  features: {
    type: 'Feature'
    geometry: { type: 'Point'; coordinates: [number, number] }
    properties: { views: number; label: string }
  }[]
}

export function viewersPath(project: string, period: ViewerPeriod): string {
  return `/api/projects/${encodeURIComponent(project)}/viewers?period=${encodeURIComponent(period)}`
}

export const loadViewers = (project: string, period: ViewerPeriod) =>
  getJson<ProjectViewers>(viewersPath(project, period))

const hourMs = 3_600_000
const dayMs = 86_400_000

/** Fills quiet hours or days with zero views so the chart covers the whole period evenly. */
export function fillTimeBuckets(
  buckets: PageViewBucket[],
  period: ViewerPeriod,
  now: Date = new Date(),
): PageViewBucket[] {
  const stepMs = period === '24h' ? hourMs : dayMs
  const count = period === '24h' ? 24 : period === '7d' ? 7 : 30

  const byTimestamp = new Map<number, number>()
  for (const item of buckets) {
    const parsed = Date.parse(item.bucket)
    if (!Number.isNaN(parsed)) {
      const aligned = Math.floor(parsed / stepMs) * stepMs
      byTimestamp.set(aligned, (byTimestamp.get(aligned) ?? 0) + item.views)
    }
  }

  const endMs = Math.floor(now.getTime() / stepMs) * stepMs
  const startMs = endMs - (count - 1) * stepMs
  const filled: PageViewBucket[] = []
  for (let i = 0; i < count; i++) {
    const ts = startMs + i * stepMs
    filled.push({
      bucket: new Date(ts).toISOString(),
      views: byTimestamp.get(ts) ?? 0,
    })
  }
  return filled
}

export function locationLabel(location: ViewerLocation): string {
  const parts = [location.city, location.state, location.country]
    .map((part) => part.trim())
    .filter((part) => part.length > 0)
  return parts.length > 0 ? parts.join(', ') : 'Unknown'
}

export function summarizeCountries(locations: ViewerLocation[]): CountrySummary[] {
  const totals = new Map<string, number>()
  for (const location of locations) {
    const country = location.country.trim() || 'Unknown'
    totals.set(country, (totals.get(country) ?? 0) + location.views)
  }
  return Array.from(totals, ([country, views]) => ({ country, views })).sort(
    (a, b) => b.views - a.views || a.country.localeCompare(b.country),
  )
}

export function toHeatMapGeoJson(locations: ViewerLocation[]): HeatMapFeatureCollection {
  return {
    type: 'FeatureCollection',
    features: locations
      .filter(
        (location): location is ViewerLocation & { longitude: number; latitude: number } =>
          location.longitude !== null && location.latitude !== null && location.views > 0,
      )
      .map((location) => ({
        type: 'Feature' as const,
        geometry: {
          type: 'Point' as const,
          coordinates: [location.longitude, location.latitude] as [number, number],
        },
        properties: {
          views: location.views,
          label: locationLabel(location),
        },
      })),
  }
}
