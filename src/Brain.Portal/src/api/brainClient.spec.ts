import { afterEach, describe, expect, it, vi } from 'vitest'
import { conversationReportText, createBrainClient, findConversationTask, isConversationResultReady, repairMojibake } from './brainClient'

describe('Brain API client', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('requires both scope values before requesting tasks', async () => {
    await expect(createBrainClient('https://brain.local').listTasks({ workspaceId: '', projectId: 'p' }))
      .rejects.toThrow('missing_scope')
  })

  it('sends both mandatory scope parameters', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ tasks: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)

    await createBrainClient('https://brain.local/').listTasks({ workspaceId: 'w one', projectId: 'p/two' })

    expect(fetchStub).toHaveBeenCalledWith(
      expect.objectContaining({
        search: '?workspaceId=w+one&projectId=p%2Ftwo',
        pathname: '/api/v1/tasks'
      }),
      expect.objectContaining({ signal: undefined })
    )
  })

  it('loads runtime summary for the selected scope', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ totalTasks: 4, activeTasks: 1, queuedTasks: 2, completedTasks: 1, failedTasks: 0, activeWorkers: 1, workers: ['astra-0'] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    await expect(createBrainClient('https://brain.local').getRuntimeSummary({ workspaceId: 'w', projectId: 'p' })).resolves.toMatchObject({ activeWorkers: 1, workers: ['astra-0'] })
    expect(fetchStub.mock.calls[0][0].pathname).toBe('/api/v1/runtime/summary')
  })

  it('requests provider readiness for the selected mapped project scope', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ providers: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)

    await createBrainClient('https://brain.local').listProviders({ workspaceId: 'w one', projectId: 'project/a' })

    expect(fetchStub.mock.calls[0][0].pathname).toBe('/api/v1/providers')
    expect(fetchStub.mock.calls[0][0].search).toBe('?workspaceId=w+one&projectId=project%2Fa')
  })

  it('maps a local folder to a persisted workspace project', async () => {
    const mapped = { id: 'agentai', projectId: '2b3530d5-e13c-4ae0-9910-8af64d041b7b', name: 'AGENTAI', slug: 'agentai', localPath: 'D:\\Project\\AGGROW\\AGENTAI' }
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ project: mapped }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)

    await expect(createBrainClient('https://brain.local').mapLocalProject('workspace-1', mapped)).resolves.toMatchObject(mapped)
    expect(fetchStub).toHaveBeenCalledWith(
      'https://brain.local/api/v1/local/projects/map',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ workspaceId: 'workspace-1', localPath: mapped.localPath, name: mapped.name })
      })
    )
  })

  it('loads project conversation topics and ordered messages', async () => {
    const fetchStub = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({ conversations: [{ id: 'c1', title: 'Topic 1' }] }), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ messages: [{ id: 'm1', role: 'user', sequence: 1 }] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    const client=createBrainClient('https://brain.local'); const scope={workspaceId:'w',projectId:'p'}
    await expect(client.listConversations(scope,'nano')).resolves.toHaveLength(1)
    await expect(client.getConversationMessages(scope,'c1')).resolves.toHaveLength(1)
    expect(fetchStub.mock.calls[0][0].search).toBe('?workspaceId=w&projectId=p&q=nano')
  })

  it('loads the full project document catalog for Wiki, BRD and Evidence tabs', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ documents: [] }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    await createBrainClient('https://brain.local').listWikiDocuments({ workspaceId: 'w', projectId: 'p' })
    expect(fetchStub.mock.calls[0][0].searchParams.get('limit')).toBe('100')
  })

  it('rejects non-success HTTP responses', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response('', { status: 503 })))

    await expect(createBrainClient('https://brain.local').listTasks({ workspaceId: 'w', projectId: 'p' }))
      .rejects.toThrow('http_503')
  })

  it('preserves AbortError for the caller to handle', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new DOMException('cancelled', 'AbortError')))

    await expect(createBrainClient('https://brain.local').listTasks({ workspaceId: 'w', projectId: 'p' }))
      .rejects.toMatchObject({ name: 'AbortError' })
  })

  it('posts a conversation message with idempotency and reads task result', async () => {
    const fetchStub = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({ conversationId: 'c1', taskId: 't1', state: 'queued', statusMessage: 'queued' }), { status: 202 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ task: { id: 't1', state: 'passed', report: 'done' } }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    vi.stubGlobal('crypto', { randomUUID: () => 'key-1' })
    const client = createBrainClient('https://brain.local/')
    const scope = { workspaceId: 'w', projectId: 'p' }
    await expect(client.sendMessage(scope, 'hello')).resolves.toMatchObject({ taskId: 't1' })
    await expect(client.getTask(scope, 't1')).resolves.toMatchObject({ state: 'passed', report: 'done' })
    expect(fetchStub.mock.calls[0][1]).toMatchObject({ method: 'POST', headers: expect.objectContaining({ 'Idempotency-Key': 'key-1' }) })
  })

  it('falls back to a compatible idempotency key when randomUUID is unavailable', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ conversationId: 'c1', taskId: 't1', state: 'queued', statusMessage: 'queued' }), { status: 202 }))
    vi.stubGlobal('fetch', fetchStub)
    vi.stubGlobal('crypto', {})

    await createBrainClient('https://brain.local').sendMessage({ workspaceId: 'w', projectId: 'p' }, 'hello')

    expect(fetchStub.mock.calls[0][1].headers['Idempotency-Key']).toMatch(/^astra-[a-z0-9-]+$/)
  })

  it('treats a persisted Codex report as the chat response', () => {
    expect(isConversationResultReady({ id: 't1', state: 'waiting_codex', report: 'A real Codex answer' })).toBe(true)
    expect(isConversationResultReady({ id: 't2', state: 'waiting_codex' })).toBe(false)
  })

  it('stops polling immediately when the worker reports a terminal runtime error', () => {
    expect(isConversationResultReady({ id: 't3', state: 'fixing', report: 'worker-error=Local Codex runner is not configured.' })).toBe(true)
  })

  it('recovers the assistant result for the compacted task instead of another task', () => {
    expect(findConversationTask('t2', [
      { id: 'm1', conversationId: 'c1', role: 'assistant', content: 'old', taskId: 't1', sequence: 1, createdAt: '' },
      { id: 'm2', conversationId: 'c1', role: 'assistant', content: 'done', taskId: 't2', sequence: 2, createdAt: '' },
    ])).toMatchObject({ id: 't2', state: 'passed', report: 'done' })
    expect(findConversationTask('missing', [
      { id: 'm1', conversationId: 'c1', role: 'assistant', content: 'old', taskId: 't1', sequence: 1, createdAt: '' },
    ])).toBeUndefined()
  })

  it('removes internal routing metadata from an Astra chat response', () => {
    expect(conversationReportText('route=agy\nstdout=ROUTE: AGY\nXin chào, tôi là Astra.\n\nworker=astra-dispatch'))
      .toBe('Xin chào, tôi là Astra.')
  })

  it('compacts repeated provider output before rendering it in chat', () => {
    const repeated = Array.from({ length: 20 }, () => 'D:/Project/AGGROW/src/App.vue').join('\n')
    const text = conversationReportText(repeated)
    expect(text).toContain('(lặp 20 lần)')
    expect(text.split('\n')).toHaveLength(1)
  })

  it('repairs a report decoded through a legacy Windows code page', () => {
    expect(repairMojibake('T├┤i l├á Astra')).toBe('Tôi là Astra')
  })

  it('repairs Vietnamese provider output decoded as CP437', () => {
    expect(repairMojibake('C├│, Astra ─æ├ú kß║┐t nß╗æi v├á ─æang hoß║ít ─æß╗Öng sß║╡n s├áng.'))
      .toBe('Có, Astra đã kết nối và đang hoạt động sẵn sàng.')
  })

  it('loads and answers the active Astra interview with scope and idempotency', async () => {
    const session = { id: 'i1', state: 'waiting_user', topic: 'nanobot-upgrade', question: { id: 'q1', prompt: 'Ưu tiên gì?', reason: 'Để lập plan', required: true, options: [] } }
    const fetchStub = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({ session }), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ session: { ...session, state: 'completed', answer: 'all' } }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    vi.stubGlobal('crypto', { randomUUID: () => 'interview-key' })
    const client = createBrainClient('https://brain.local')
    const scope = { workspaceId: 'w', projectId: 'p' }

    await expect(client.getActiveInterview(scope)).resolves.toMatchObject({ id: 'i1' })
    await expect(client.answerInterview(scope, 'i1', 'all')).resolves.toMatchObject({ state: 'completed' })
    expect(fetchStub.mock.calls[0][0].search).toBe('?workspaceId=w&projectId=p')
    expect(fetchStub.mock.calls[1][1].headers['Idempotency-Key']).toBe('interview-key')
  })

  it('posts a codex decision for waiting codex tasks', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response('{}', { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    const client = createBrainClient('https://brain.local')
    const scope = { workspaceId: 'w', projectId: 'p' }
    const request = {
      taskId: 'task-codex-1',
      decision: 'Approve' as const,
      codexClientId: 'codex-browser',
      correlationId: 'corr-1',
      reason: 'Looks good'
    }

    await client.decideCodexTask(scope, request)

    expect(fetchStub).toHaveBeenCalledWith(
      'https://brain.local/api/v1/tasks/task-codex-1/codex-decision',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({
          ...request,
          workspaceId: scope.workspaceId,
          projectId: scope.projectId
        })
      })
    )
  })

  it('configures a remote provider without reading the API key back', async () => {
    const leakedApiKey = ['backend', 'leak'].join('-')
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ provider: { id: 'groq', configured: true, status: 'ready', apiKey: leakedApiKey } }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    const client = createBrainClient('https://brain.local')
    const apiKey = ['secret', 'input'].join('-')
    const provider = await client.configureProvider('groq', { model: 'llama-3.3-70b-versatile', endpoint: 'https://api.groq.com/openai/v1', apiKey, enabled: true })
    expect(provider).not.toHaveProperty('apiKey')
    expect(fetchStub).toHaveBeenCalledWith('https://brain.local/api/v1/providers/groq/configure', expect.objectContaining({ method: 'POST' }))
    expect(JSON.parse(fetchStub.mock.calls[0][1].body)).toMatchObject({ apiKey })
  })

  it('creates, lists and decides durable approvals with scope and idempotency', async () => {
    const approval = { id: 'approval-1', status: 'pending', actionHash: 'a'.repeat(64), decisions: [] }
    const fetchStub = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({ approval }), { status: 201 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ approvals: [approval] }), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ approval: { ...approval, status: 'approved' } }), { status: 200 }))
    vi.stubGlobal('fetch', fetchStub)
    vi.stubGlobal('crypto', { randomUUID: () => 'approval-key' })
    const client = createBrainClient('https://brain.local')
    const scope = { workspaceId: 'w1', projectId: 'agentai' }

    await client.createApproval(scope, { actionType: 'skill', actionHash: 'a'.repeat(64), target: 'nanobot-skill', actor: 'human-owner', reason: 'Review', idempotencyKey: 'stable-skill-request' })
    await client.listApprovals(scope)
    await client.decideApproval(scope, 'approval-1', { status: 'approved', actionHash: 'a'.repeat(64), actor: 'human-owner', reason: 'Approved' })

    expect(fetchStub.mock.calls[0][1]).toMatchObject({ method: 'POST', headers: expect.objectContaining({ 'Idempotency-Key': 'stable-skill-request' }) })
    expect(JSON.parse(fetchStub.mock.calls[0][1].body)).not.toHaveProperty('idempotencyKey')
    expect(fetchStub.mock.calls[1][0].search).toBe('?workspaceId=w1&projectId=agentai')
    expect(fetchStub.mock.calls[2][0]).toBe('https://brain.local/api/v1/approvals/approval-1/decisions')
  })

  it('sends the approved canonical hash and a stable idempotency key when granting task permission', async () => {
    const fetchStub = vi.fn().mockResolvedValue(new Response(JSON.stringify({ state: 'queued' }), { status: 202 }))
    vi.stubGlobal('fetch', fetchStub)
    const client = createBrainClient('https://brain.local')
    const hash = 'f'.repeat(64)

    await client.approveTaskPermission({ workspaceId: 'w1', projectId: 'agentai' }, 'task-1', 'unsandboxed', hash)

    expect(fetchStub).toHaveBeenCalledWith('https://brain.local/api/v1/tasks/task-1/permissions/approve', expect.objectContaining({
      method: 'POST',
      headers: expect.objectContaining({ 'Idempotency-Key': `permission-grant-task-1-${hash}` }),
    }))
    expect(JSON.parse(fetchStub.mock.calls[0][1].body)).toEqual({ workspaceId: 'w1', projectId: 'agentai', permission: 'unsandboxed', actionHash: hash })
  })
})
