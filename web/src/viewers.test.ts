import { describe, expect, it } from 'vitest'
import {
  circleRadiusExpression,
  fillTimeBuckets,
  heatmapWeightExpression,
  locationLabel,
  summarizeCountries,
  toHeatMapGeoJson,
  viewersPath,
  type ViewerLocation,
} from './viewers'

describe('viewersPath', () => {
  it('encodes the project name and passes the period', () => {
    expect(viewersPath('Score Map', '30d')).toBe('/api/projects/Score%20Map/viewers?period=30d')
  })
})

describe('fillTimeBuckets', () => {
  it('fills 24 hourly buckets for a day and preserves recorded views', () => {
    const now = new Date('2026-12-02T15:35:00Z')
    const filled = fillTimeBuckets(
      [
        { bucket: '2026-12-02T13:00:00Z', views: 5 },
        { bucket: '2026-12-02T15:00:00Z', views: 12 },
      ],
      '24h',
      now,
    )

    expect(filled).toHaveLength(24)
    expect(filled[0].bucket).toBe('2026-12-01T16:00:00.000Z')
    expect(filled[21]).toEqual({ bucket: '2026-12-02T13:00:00.000Z', views: 5 })
    expect(filled[22]).toEqual({ bucket: '2026-12-02T14:00:00.000Z', views: 0 })
    expect(filled[23]).toEqual({ bucket: '2026-12-02T15:00:00.000Z', views: 12 })
  })

  it('fills 7 daily buckets for a week and 30 for a month', () => {
    const now = new Date('2026-12-07T18:00:00Z')
    const week = fillTimeBuckets([{ bucket: '2026-12-05T00:00:00Z', views: 9 }], '7d', now)
    const month = fillTimeBuckets([], '30d', now)

    expect(week).toHaveLength(7)
    expect(week[0].bucket).toBe('2026-12-01T00:00:00.000Z')
    expect(week[4]).toEqual({ bucket: '2026-12-05T00:00:00.000Z', views: 9 })
    expect(week[6].bucket).toBe('2026-12-07T00:00:00.000Z')
    expect(month).toHaveLength(30)
  })

  it('keeps an earlier partial bin from a rolling query so no recorded views are dropped', () => {
    const now = new Date('2026-12-07T18:00:00Z')
    const week = fillTimeBuckets(
      [
        { bucket: '2026-11-30T00:00:00Z', views: 4 },
        { bucket: '2026-12-07T00:00:00Z', views: 6 },
      ],
      '7d',
      now,
    )

    expect(week).toHaveLength(8)
    expect(week[0]).toEqual({ bucket: '2026-11-30T00:00:00.000Z', views: 4 })
    expect(week[7]).toEqual({ bucket: '2026-12-07T00:00:00.000Z', views: 6 })
  })
})

describe('locationLabel', () => {
  it('joins city, state and country, skipping blank parts', () => {
    expect(locationLabel({ city: 'Austin', state: 'Texas', country: 'United States', views: 4, longitude: null, latitude: null }))
      .toBe('Austin, Texas, United States')
    expect(locationLabel({ city: '', state: '', country: 'Japan', views: 2, longitude: null, latitude: null }))
      .toBe('Japan')
    expect(locationLabel({ city: '', state: '', country: '', views: 1, longitude: null, latitude: null }))
      .toBe('Unknown')
  })
})

describe('summarizeCountries', () => {
  it('aggregates cities into country totals sorted by views descending', () => {
    const locations: ViewerLocation[] = [
      { city: 'Austin', state: 'Texas', country: 'United States', views: 10, longitude: -97.74, latitude: 30.27 },
      { city: 'Seattle', state: 'Washington', country: 'United States', views: 15, longitude: -122.33, latitude: 47.61 },
      { city: 'London', state: '', country: 'United Kingdom', views: 12, longitude: -0.12, latitude: 51.5 },
      { city: '', state: '', country: '', views: 2, longitude: null, latitude: null },
    ]

    expect(summarizeCountries(locations)).toEqual([
      { country: 'United States', views: 25 },
      { country: 'United Kingdom', views: 12 },
      { country: 'Unknown', views: 2 },
    ])
  })
})

describe('toHeatMapGeoJson', () => {
  it('emits point features only for located places with positive views', () => {
    const geo = toHeatMapGeoJson([
      { city: 'Austin', state: 'Texas', country: 'United States', views: 10, longitude: -97.74, latitude: 30.27 },
      { city: '', state: '', country: '', views: 3, longitude: null, latitude: null },
      { city: 'London', state: '', country: 'United Kingdom', views: 0, longitude: -0.12, latitude: 51.5 },
    ])

    expect(geo.type).toBe('FeatureCollection')
    expect(geo.features).toEqual([
      {
        type: 'Feature',
        geometry: { type: 'Point', coordinates: [-97.74, 30.27] },
        properties: { views: 10, label: 'Austin, Texas, United States' },
      },
    ])
  })
})

describe('heat map paint expressions', () => {
  it('uses a constant circle radius when maxViews is 1 to avoid duplicate MapLibre stops', () => {
    expect(circleRadiusExpression(0)).toBe(6)
    expect(circleRadiusExpression(1)).toBe(6)
    expect(circleRadiusExpression(10)).toEqual(['interpolate', ['linear'], ['get', 'views'], 1, 4, 10, 11])
    expect(heatmapWeightExpression(0)).toEqual(['interpolate', ['linear'], ['get', 'views'], 0, 0, 1, 1])
  })
})
