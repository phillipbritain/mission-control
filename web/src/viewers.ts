import type * as maplibregl from 'maplibre-gl'
import { getJson } from './api'

/** The time periods the Viewers section offers, as the server names them. */
export const viewerPeriods = ['24h', '7d', '30d'] as const
export type ViewerPeriod = (typeof viewerPeriods)[number]

const hourMs = 3_600_000
const dayMs = 86_400_000

export interface ViewerPeriodConfig {
  label: string
  stepMs: number
  count: number
  formatBucket: (iso: string) => string
}

export const viewerPeriodConfig: Record<ViewerPeriod, ViewerPeriodConfig> = {
  '24h': {
    label: 'Day (24h)',
    stepMs: hourMs,
    count: 24,
    formatBucket: (iso) => new Date(iso).toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' }),
  },
  '7d': {
    label: 'Week (7d)',
    stepMs: dayMs,
    count: 7,
    formatBucket: (iso) => new Date(iso).toLocaleDateString(undefined, { month: 'short', day: 'numeric' }),
  },
  '30d': {
    label: 'Month (30d)',
    stepMs: dayMs,
    count: 30,
    formatBucket: (iso) => new Date(iso).toLocaleDateString(undefined, { month: 'short', day: 'numeric' }),
  },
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

export function formatViews(views: number): string {
  return `${views.toLocaleString()} ${views === 1 ? 'view' : 'views'}`
}

/**
 * Fills quiet hours or days with zero views so the chart covers the whole period evenly.
 * Extends the start backward if App Insights returned an earlier partial bin from a rolling range,
 * so no recorded views are dropped from the chart.
 */
export function fillTimeBuckets(
  buckets: PageViewBucket[],
  period: ViewerPeriod,
  now: Date = new Date(),
): PageViewBucket[] {
  const { stepMs, count } = viewerPeriodConfig[period]

  const byTimestamp = new Map<number, number>()
  let earliestRecorded: number | null = null
  for (const item of buckets) {
    const parsed = Date.parse(item.bucket)
    if (!Number.isNaN(parsed)) {
      const aligned = Math.floor(parsed / stepMs) * stepMs
      byTimestamp.set(aligned, (byTimestamp.get(aligned) ?? 0) + item.views)
      if (earliestRecorded === null || aligned < earliestRecorded) {
        earliestRecorded = aligned
      }
    }
  }

  const endMs = Math.floor(now.getTime() / stepMs) * stepMs
  const defaultStartMs = endMs - (count - 1) * stepMs
  const startMs = earliestRecorded !== null && earliestRecorded < defaultStartMs ? earliestRecorded : defaultStartMs

  const filled: PageViewBucket[] = []
  for (let ts = startMs; ts <= endMs; ts += stepMs) {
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

/** Builds a MapLibre heatmap-weight expression with strictly ascending stops. */
export function heatmapWeightExpression(maxViews: number): maplibregl.ExpressionSpecification {
  return ['interpolate', ['linear'], ['get', 'views'], 0, 0, Math.max(1, maxViews), 1]
}

/** Builds a MapLibre circle-radius value, avoiding duplicate stops when maxViews <= 1. */
export function circleRadiusExpression(maxViews: number): number | maplibregl.ExpressionSpecification {
  return maxViews <= 1 ? 6 : ['interpolate', ['linear'], ['get', 'views'], 1, 4, maxViews, 11]
}
