import { useState } from 'react'
import type { Project } from './projects'
import { Section } from './Section'
import {
  formatCurrency, formatTelemetryGb, loadCosts, loadExceptions, loadPackages, loadSite, loadUsage,
  logRanges, searchLogs, severities, type LogRange, type LogSearch,
} from './status'
import { formatTime } from './time'
import { useLoad } from './useLoad'
import { ViewersSection } from './ViewersSection'

/** A project's status page: its site, viewers, crashes and exceptions, logs and packages. */
export function StatusPage({ project }: { project: Project }) {
  return (
    <>
      <p>
        <a href="/">Mission Control</a> ›
      </p>
      <h1>{project.name}</h1>
      <p>
        <a href={project.siteUrl}>Site</a> ·{' '}
        <a href={`https://github.com/${project.gitHubRepository}`}>GitHub</a>
      </p>
      <Site project={project.name} />
      <ViewersSection project={project.name} />
      <Usage project={project.name} />
      <Costs project={project.name} />
      <Exceptions project={project.name} />
      <Logs project={project.name} />
      <Packages project={project.name} />
    </>
  )
}

function Site({ project }: { project: string }) {
  const loaded = useLoad(`site ${project}`, () => loadSite(project))
  return (
    <Section title="Site" loaded={loaded}>
      {(site) => (
        <>
          <p className={site.up ? 'up' : 'down'}>
            {site.up ? 'Up' : 'Down'}
            {site.httpStatus !== null && ` (${site.httpStatus})`}
          </p>
          {site.problem && <p role="alert" className="failed">{site.problem}</p>}
          {site.revision && (
            <dl>
              <dt>Revision</dt>
              <dd>{site.revision.name}</dd>
              <dt>State</dt>
              <dd>{[site.revision.runningState, site.revision.healthState].filter(Boolean).join(', ')}</dd>
              {site.revision.createdOn && (
                <>
                  <dt>Since</dt>
                  <dd>{formatTime(site.revision.createdOn)}</dd>
                </>
              )}
              <dt>Image</dt>
              <dd className="wrap">{site.revision.image}</dd>
            </dl>
          )}
        </>
      )}
    </Section>
  )
}

function Usage({ project }: { project: string }) {
  const loaded = useLoad(`usage ${project}`, () => loadUsage(project))
  return (
    <Section title="Resource usage, last 7 days" loaded={loaded}>
      {(usage) => (
        <>
          {usage.problems.map((problem) => (
            <p key={problem} role="alert" className="failed">{problem}</p>
          ))}
          <dl>
            {usage.cpu && (
              <>
                <dt>CPU</dt>
                <dd>
                  {usage.cpu.average.toFixed(3)} cores avg · {usage.cpu.max.toFixed(3)} peak
                  {usage.cpu.limit !== null && ` (limit ${usage.cpu.limit} cores)`}
                </dd>
              </>
            )}
            {usage.memory && (
              <>
                <dt>Memory</dt>
                <dd>
                  {Math.round(usage.memory.average)} MiB avg · {Math.round(usage.memory.max)} MiB peak
                  {usage.memory.limit !== null && ` (limit ${Math.round(usage.memory.limit)} MiB)`}
                </dd>
              </>
            )}
            {usage.replicas && (
              <>
                <dt>Replicas</dt>
                <dd>
                  {usage.replicas.average.toFixed(1)} avg · {Math.round(usage.replicas.max)} peak
                  {usage.replicas.minConfigured !== null && usage.replicas.maxConfigured !== null &&
                    ` (configured ${usage.replicas.minConfigured}–${usage.replicas.maxConfigured})`}
                </dd>
              </>
            )}
            {usage.telemetry && (
              <>
                <dt>Telemetry (MTD)</dt>
                <dd>
                  {formatTelemetryGb(usage.telemetry.monthToDateGb)} of {usage.telemetry.freeAllowanceGb.toFixed(0)} GB free
                  {' '}({((usage.telemetry.monthToDateGb / usage.telemetry.freeAllowanceGb) * 100).toFixed(1)}%)
                </dd>
                <dt>Daily cap</dt>
                <dd>
                  {usage.telemetry.dailyCapGb !== null ? (
                    <>
                      {usage.telemetry.dailyCapGb.toFixed(2)} GB/day · peak day{' '}
                      {formatTelemetryGb(usage.telemetry.peakDayGb)} ({(usage.telemetry.peakPercentOfCap ?? 0).toFixed(1)}% of cap)
                    </>
                  ) : (
                    'Uncapped'
                  )}
                </dd>
              </>
            )}
          </dl>
          {usage.telemetry && usage.telemetry.days.length > 0 && (
            <table className="metrics-table">
              <thead>
                <tr>
                  <th>Day (UTC)</th>
                  <th>Telemetry</th>
                  {usage.telemetry.dailyCapGb !== null && <th>Of daily cap</th>}
                </tr>
              </thead>
              <tbody>
                {usage.telemetry.days.map((day) => (
                  <tr key={day.date}>
                    <td>{day.date}</td>
                    <td>{formatTelemetryGb(day.gb)}</td>
                    {usage.telemetry!.dailyCapGb !== null && (
                      <td>{day.percentOfCap !== null ? `${day.percentOfCap.toFixed(1)}%` : '—'}</td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </>
      )}
    </Section>
  )
}

function Costs({ project }: { project: string }) {
  const loaded = useLoad(`costs ${project}`, () => loadCosts(project))
  return (
    <Section title="Costs" loaded={loaded}>
      {(costs) => (
        <dl>
          <dt>Month to date</dt>
          <dd>
            {formatCurrency(costs.monthToDate, costs.currency)}{' '}
            <span className="muted">({costs.periodStart} to {costs.periodEnd})</span>
          </dd>
          <dt>Estimated month</dt>
          <dd>
            {formatCurrency(costs.estimatedMonth, costs.currency)}{' '}
            <span className="muted">({costs.estimateSource})</span>
          </dd>
        </dl>
      )}
    </Section>
  )
}

function Exceptions({ project }: { project: string }) {
  const loaded = useLoad(`exceptions ${project}`, () => loadExceptions(project))
  return (
    <Section title="Crashes and exceptions, last 7 days" loaded={loaded}>
      {(exceptions) =>
        exceptions.length === 0 ? (
          <p className="muted">None.</p>
        ) : (
          <ul className="rows">
            {exceptions.map((exception) => (
              <li key={`${exception.problemId} ${exception.exceptionType}`}>
                <div>
                  {exception.crash && <span className="badge down">Crash</span>} <strong>{exception.exceptionType}</strong>{' '}
                  ×{exception.count}
                </div>
                <div className="wrap">{exception.message}</div>
                <div className="muted">Last {formatTime(exception.lastSeen)} · first {formatTime(exception.firstSeen)}</div>
              </li>
            ))}
          </ul>
        )
      }
    </Section>
  )
}

function Logs({ project }: { project: string }) {
  const [draft, setDraft] = useState<LogSearch>({ text: '', minimumSeverity: 2, range: '24h' })
  const [search, setSearch] = useState(draft)
  const loaded = useLoad(`logs ${project} ${JSON.stringify(search)}`, () => searchLogs(project, search))

  const form = (
    <form
      className="search"
      onSubmit={(event) => {
        event.preventDefault()
        setSearch(draft)
      }}
    >
      <input
        type="search"
        placeholder="Search the logs"
        aria-label="Search the logs"
        value={draft.text}
        onChange={(event) => setDraft({ ...draft, text: event.target.value })}
      />
      <select
        aria-label="Least severe level"
        value={draft.minimumSeverity}
        onChange={(event) => setDraft({ ...draft, minimumSeverity: Number(event.target.value) })}
      >
        {severities.map((name, level) => (
          <option key={name} value={level}>
            {name} and up
          </option>
        ))}
      </select>
      <select
        aria-label="Time range"
        value={draft.range}
        onChange={(event) => setDraft({ ...draft, range: event.target.value as LogRange })}
      >
        {logRanges.map((range) => (
          <option key={range} value={range}>
            Last {range}
          </option>
        ))}
      </select>
      <button type="submit">Search</button>
    </form>
  )

  return (
    <Section title="Logs" loaded={loaded} actions={form}>
      {(lines) =>
        lines.length === 0 ? (
          <p className="muted">No lines match.</p>
        ) : (
          <ul className="rows logs">
            {lines.map((line, index) => (
              <li key={index}>
                <span className="muted">{formatTime(line.time)}</span>{' '}
                <span className={`severity severity-${line.severity}`}>{severities[line.severity] ?? line.severity}</span>{' '}
                <span className="muted">{line.category}</span>
                <div className="wrap">{line.message}</div>
              </li>
            ))}
          </ul>
        )
      }
    </Section>
  )
}

function Packages({ project }: { project: string }) {
  const loaded = useLoad(`packages ${project}`, () => loadPackages(project))
  return (
    <Section title="Packages" loaded={loaded}>
      {(packages) => (
        <>
          <h3>Security alerts</h3>
          {packages.securityAlerts.length === 0 ? (
            <p className="muted">None open.</p>
          ) : (
            <ul className="rows">
              {packages.securityAlerts.map((alert) => (
                <li key={alert.number}>
                  <span className={`badge severity-${alert.severity}`}>{alert.severity}</span>{' '}
                  <a href={alert.url}>
                    {alert.package} ({alert.ecosystem})
                  </a>
                  <div>{alert.summary}</div>
                </li>
              ))}
            </ul>
          )}
          <h3>Outdated (Dependabot pull requests)</h3>
          {packages.pullRequests.length === 0 ? (
            <p className="muted">None open.</p>
          ) : (
            <ul className="rows">
              {packages.pullRequests.map((pull) => (
                <li key={pull.number}>
                  <a href={pull.url}>{pull.title}</a> <span className="muted">since {formatTime(pull.createdAt)}</span>
                </li>
              ))}
            </ul>
          )}
        </>
      )}
    </Section>
  )
}
