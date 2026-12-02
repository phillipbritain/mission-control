/** Reads JSON from the server; on failure, throws the server's own account of it (its problem detail). */
export async function getJson<T>(path: string, fetchFrom: typeof fetch = fetch): Promise<T> {
  const response = await fetchFrom(path)
  if (!response.ok) throw new Error(await problemOf(response))
  return (await response.json()) as T
}

async function problemOf(response: Response): Promise<string> {
  try {
    const problem = (await response.json()) as { detail?: string; title?: string }
    if (problem.detail || problem.title) return (problem.detail ?? problem.title)!
  } catch {
    // Not a problem document: fall back to the status.
  }
  return `${response.status} ${response.statusText}`.trim()
}
