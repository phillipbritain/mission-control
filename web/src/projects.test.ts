import { describe, expect, it } from 'vitest'
import { loadProjects, type Project } from './projects'

const scoreMap: Project = {
  name: 'ScoreMap',
  gitHubRepository: 'phillipbritain/ScoreMap',
  siteUrl: 'https://scoremap.example',
  resourceGroup: 'scoremap-rg',
  containerApp: 'scoremap',
  appInsights: 'scoremap-insights',
}

describe('loadProjects', () => {
  it('returns the server’s projects', async () => {
    const fetchFrom = async () => Response.json([scoreMap])

    expect(await loadProjects(fetchFrom)).toEqual([scoreMap])
  })

  it('throws when the server fails', async () => {
    const fetchFrom = async () => new Response('', { status: 502, statusText: 'Bad Gateway' })

    await expect(loadProjects(fetchFrom)).rejects.toThrow('502 Bad Gateway')
  })
})
