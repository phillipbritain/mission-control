import * as maplibregl from 'maplibre-gl'
import 'maplibre-gl/dist/maplibre-gl.css'
import { useEffect, useRef, useState } from 'react'
import { toHeatMapGeoJson, type ViewerLocation } from './viewers'

const mapStyleUrl = 'https://tiles.openfreemap.org/styles/positron'
const sourceId = 'viewers'
const heatLayerId = 'viewers-heat'
const pointLayerId = 'viewers-points'

/** A MapLibre heat map of where viewers are, weighted by page views. */
export function ViewerHeatMap({ locations }: { locations: ViewerLocation[] }) {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<maplibregl.Map | null>(null)
  const loadedRef = useRef(false)
  const latestLocationsRef = useRef(locations)
  const [mapError, setMapError] = useState<string | null>(null)

  useEffect(() => {
    const container = containerRef.current
    if (!container) return

    let cancelled = false
    let map: maplibregl.Map
    try {
      map = new maplibregl.Map({
        container,
        style: mapStyleUrl,
        center: [0, 20],
        zoom: 1.2,
        attributionControl: { compact: true },
      })
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Could not start the map.'
      queueMicrotask(() => {
        if (!cancelled) setMapError(message)
      })
      return () => {
        cancelled = true
      }
    }

    map.addControl(new maplibregl.NavigationControl({ showCompass: false }), 'top-right')
    mapRef.current = map

    map.on('load', () => {
      loadedRef.current = true
      const geo = toHeatMapGeoJson(latestLocationsRef.current)
      const maxViews = Math.max(1, ...geo.features.map((feature) => feature.properties.views))

      map.addSource(sourceId, { type: 'geojson', data: geo })

      map.addLayer({
        id: heatLayerId,
        type: 'heatmap',
        source: sourceId,
        paint: {
          'heatmap-weight': ['interpolate', ['linear'], ['get', 'views'], 0, 0, maxViews, 1],
          'heatmap-intensity': ['interpolate', ['linear'], ['zoom'], 0, 1, 8, 2.5],
          'heatmap-color': [
            'interpolate',
            ['linear'],
            ['heatmap-density'],
            0, 'rgba(33, 102, 172, 0)',
            0.2, 'rgb(103, 169, 207)',
            0.4, 'rgb(209, 229, 240)',
            0.6, 'rgb(253, 219, 199)',
            0.8, 'rgb(239, 138, 98)',
            1, 'rgb(178, 24, 43)',
          ],
          'heatmap-radius': ['interpolate', ['linear'], ['zoom'], 0, 16, 8, 34],
          'heatmap-opacity': ['interpolate', ['linear'], ['zoom'], 6, 0.85, 10, 0.35],
        },
      })

      map.addLayer({
        id: pointLayerId,
        type: 'circle',
        source: sourceId,
        minzoom: 3,
        paint: {
          'circle-radius': ['interpolate', ['linear'], ['get', 'views'], 1, 4, maxViews, 11],
          'circle-color': 'rgba(178, 24, 43, 0.75)',
          'circle-stroke-color': '#ffffff',
          'circle-stroke-width': 1,
          'circle-opacity': ['interpolate', ['linear'], ['zoom'], 3, 0.25, 6, 0.85],
        },
      })

      map.on('mouseenter', pointLayerId, () => {
        map.getCanvas().style.cursor = 'pointer'
      })
      map.on('mouseleave', pointLayerId, () => {
        map.getCanvas().style.cursor = ''
      })
      map.on('click', pointLayerId, (event: maplibregl.MapLayerMouseEvent) => {
        const feature = event.features?.[0]
        if (!feature || feature.geometry.type !== 'Point') return
        const [lng, lat] = feature.geometry.coordinates
        const label = String(feature.properties?.label ?? 'Unknown')
        const views = Number(feature.properties?.views ?? 0)
        new maplibregl.Popup({ closeButton: false })
          .setLngLat([lng, lat])
          .setText(`${label}: ${views.toLocaleString()} ${views === 1 ? 'view' : 'views'}`)
          .addTo(map)
      })
    })

    return () => {
      cancelled = true
      loadedRef.current = false
      mapRef.current = null
      map.remove()
    }
  }, [])

  useEffect(() => {
    latestLocationsRef.current = locations
    const map = mapRef.current
    if (!map || !loadedRef.current) return
    const source = map.getSource(sourceId) as maplibregl.GeoJSONSource | undefined
    if (!source) return

    const geo = toHeatMapGeoJson(locations)
    const maxViews = Math.max(1, ...geo.features.map((feature) => feature.properties.views))
    source.setData(geo)
    map.setPaintProperty(heatLayerId, 'heatmap-weight', ['interpolate', ['linear'], ['get', 'views'], 0, 0, maxViews, 1])
    map.setPaintProperty(pointLayerId, 'circle-radius', ['interpolate', ['linear'], ['get', 'views'], 1, 4, maxViews, 11])
  }, [locations])

  if (mapError) {
    return <p role="alert" className="failed">{mapError}</p>
  }

  return <div ref={containerRef} className="heatmap" aria-label="Heat map of viewer locations" />
}
