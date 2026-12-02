import { describe, expect, it } from 'vitest'
import { getJson } from './api'
import { projectNameFromPath, statusPagePath } from './projects'
import { formatCurrency, formatTelemetryGb, logsPath } from './status'

describe('getJson', () => {
  it('throws the server’s problem detail', async () => {
    const fetchFrom = async () =>
      Response.json({ title: 'Bad Gateway', detail: 'No GitHub token is set' }, { status: 502 })

    await expect(getJson('/api/x', fetchFrom)).rejects.toThrow('No GitHub token is set')
  })
})

describe('status page addresses', () => {
  it('round-trips a project name', () => {
    const path = statusPagePath({ name: 'Score Map' })

    expect(path).toBe('/projects/Score%20Map')
    expect(projectNameFromPath(path)).toBe('Score Map')
  })

  it('finds no project on the home page', () => {
    expect(projectNameFromPath('/')).toBeUndefined()
  })
})

describe('logsPath', () => {
  it('leaves out an empty search, so every line matches', () => {
    expect(logsPath('ScoreMap', { text: '  ', minimumSeverity: 0, range: '24h' })).toBe(
      '/api/projects/ScoreMap/logs?severity=0&range=24h',
    )
  })

  it('sends the search text trimmed and encoded', () => {
    expect(logsPath('ScoreMap', { text: ' missed highlight ', minimumSeverity: 2, range: '7d' })).toBe(
      '/api/projects/ScoreMap/logs?severity=2&range=7d&search=missed+highlight',
    )
  })
})

describe('usage and cost formatting', () => {
  it('formats USD currency amounts', () => {
    expect(formatCurrency(2.681, 'USD')).toBe('$2.68')
    expect(formatCurrency(0, 'USD')).toBe('$0.00')
  })

  it('shows MB for tiny telemetry volumes and GB for larger ones', () => {
    expect(formatTelemetryGb(0)).toBe('0 MB')
    expect(formatTelemetryGb(0.00018)).toBe('0.18 MB')
    expect(formatTelemetryGb(0.15)).toBe('0.15 GB')
  })
})
