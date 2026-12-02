import { useState } from 'react'
import { Section } from './Section'
import { useLoad } from './useLoad'
import { ViewerHeatMap } from './ViewerHeatMap'
import {
  fillTimeBuckets,
  loadViewers,
  locationLabel,
  summarizeCountries,
  viewerPeriodLabels,
  viewerPeriods,
  type PageViewBucket,
  type ViewerPeriod,
} from './viewers'

/** Page views over time, unique and returning viewers, and a MapLibre heat map for one project. */
export function ViewersSection({ project }: { project: string }) {
  const [period, setPeriod] = useState<ViewerPeriod>('7d')
  const loaded = useLoad(`viewers ${project} ${period}`, () => loadViewers(project, period))

  const controls = (
    <div className="period-picker" role="group" aria-label="Viewer time period">
      {viewerPeriods.map((option) => (
        <button
          key={option}
          type="button"
          className={period === option ? 'active' : undefined}
          aria-pressed={period === option}
          onClick={() => setPeriod(option)}
        >
          {viewerPeriodLabels[option]}
        </button>
      ))}
    </div>
  )

  return (
    <Section title="Viewers" loaded={loaded} actions={controls}>
      {(viewers) => {
        const countries = summarizeCountries(viewers.locations)
        return (
          <>
            <dl className="viewer-stats">
              <div>
                <dt>Page views</dt>
                <dd>{viewers.totalViews.toLocaleString()}</dd>
              </div>
              <div>
                <dt>Unique viewers</dt>
                <dd>{viewers.uniqueViewers.toLocaleString()}</dd>
              </div>
              <div>
                <dt>Returning viewers</dt>
                <dd>{viewers.returningViewers.toLocaleString()}</dd>
              </div>
            </dl>
            <p className="muted viewer-note">
              Unique and returning viewers count only viewers who accepted cookies. Page views and locations include all viewers.
            </p>

            <h3>Page views over time</h3>
            <PageViewsChart buckets={fillTimeBuckets(viewers.pageViews, period)} period={period} />

            <h3>Where viewers are</h3>
            <ViewerHeatMap locations={viewers.locations} />
            {viewers.locations.length === 0 ? (
              <p className="muted">No page views in this period.</p>
            ) : (
              <div className="location-lists">
                <div>
                  <h4>By city</h4>
                  <ul className="rows">
                    {viewers.locations.slice(0, 15).map((location) => {
                      const label = locationLabel(location)
                      return (
                        <li key={`${location.city}|${location.state}|${location.country}`} className="location-row">
                          <span>{label}</span>
                          <strong>{location.views.toLocaleString()}</strong>
                        </li>
                      )
                    })}
                  </ul>
                </div>
                <div>
                  <h4>By country</h4>
                  <ul className="rows">
                    {countries.slice(0, 15).map((entry) => (
                      <li key={entry.country} className="location-row">
                        <span>{entry.country}</span>
                        <strong>{entry.views.toLocaleString()}</strong>
                      </li>
                    ))}
                  </ul>
                </div>
              </div>
            )}
          </>
        )
      }}
    </Section>
  )
}

function PageViewsChart({ buckets, period }: { buckets: PageViewBucket[]; period: ViewerPeriod }) {
  const maxViews = Math.max(1, ...buckets.map((bucket) => bucket.views))
  const width = 600
  const height = 120
  const gap = 3
  const barWidth = Math.max(2, (width - gap * (buckets.length - 1)) / buckets.length)

  const formatBucket = (iso: string) => {
    const date = new Date(iso)
    return period === '24h'
      ? date.toLocaleTimeString(undefined, { hour: 'numeric', minute: '2-digit' })
      : date.toLocaleDateString(undefined, { month: 'short', day: 'numeric' })
  }

  const first = buckets[0]
  const middle = buckets[Math.floor(buckets.length / 2)]
  const last = buckets[buckets.length - 1]

  return (
    <div className="views-chart">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        preserveAspectRatio="none"
        role="img"
        aria-label={`Page views over ${viewerPeriodLabels[period]}`}
      >
        {buckets.map((bucket, index) => {
          const barHeight = bucket.views === 0 ? 2 : Math.max(4, (bucket.views / maxViews) * (height - 8))
          const x = index * (barWidth + gap)
          const y = height - barHeight
          return (
            <rect
              key={bucket.bucket}
              x={x}
              y={y}
              width={barWidth}
              height={barHeight}
              rx={1.5}
              className={bucket.views === 0 ? 'bar-empty' : 'bar'}
            >
              <title>{`${formatBucket(bucket.bucket)}: ${bucket.views.toLocaleString()} ${bucket.views === 1 ? 'view' : 'views'}`}</title>
            </rect>
          )
        })}
      </svg>
      <div className="views-chart-axis muted">
        <span>{first ? formatBucket(first.bucket) : ''}</span>
        <span>{middle ? formatBucket(middle.bucket) : ''}</span>
        <span>{last ? formatBucket(last.bucket) : ''}</span>
      </div>
    </div>
  )
}
