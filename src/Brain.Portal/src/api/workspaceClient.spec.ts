import { afterEach, describe, expect, it, vi } from 'vitest'
import { createBrainClient } from './brainClient'

describe('workspace shell API contracts', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('requests available workspaces before a workspace has been selected', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ workspaces: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)

    await expect(createBrainClient('https://brain.local').listWorkspaces()).resolves.toEqual([])

    expect(fetchStub).toHaveBeenCalledWith(
      expect.objectContaining({ pathname: '/api/v1/workspaces' }),
      expect.objectContaining({ signal: undefined })
    )
  })

  it('keeps the project query scoped to the selected workspace', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ projects: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)

    await createBrainClient('https://brain.local').listProjects('workspace/one')

    expect(fetchStub).toHaveBeenCalledWith(
      expect.objectContaining({ pathname: '/api/v1/workspaces/workspace%2Fone/projects' }),
      expect.objectContaining({ signal: undefined })
    )
  })

  it('sends a wiki import to the selected workspace and project', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ document: { id: 'doc-1' } }), { status: 202 }))
    vi.stubGlobal('fetch', fetchStub)
    vi.stubGlobal('crypto', { randomUUID: () => 'key-1' })

    await createBrainClient('https://brain.local').importWikiDocument(
      { workspaceId: 'w', projectId: 'p' },
      { title: 'Runbook', content: 'Nội dung' }
    )

    expect(fetchStub).toHaveBeenCalledWith(
      'https://brain.local/api/v1/knowledge/documents/import',
      expect.objectContaining({
        method: 'POST',
        headers: expect.objectContaining({ 'Idempotency-Key': 'key-1' }),
        body: JSON.stringify({ title: 'Runbook', content: 'Nội dung', workspaceId: 'w', projectId: 'p' })
      })
    )
  })
})

