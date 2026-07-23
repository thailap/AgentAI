export interface TaskScope { workspaceId:string; projectId:string }
export interface ApiTask { id:string; title?:string; state:string; text?:string; report?:string; payload?:string; workerId?:string; createdAt?:string }
export interface RuntimeSummary { totalTasks:number; activeTasks:number; queuedTasks:number; completedTasks:number; failedTasks:number; activeWorkers:number; workers:string[]; capturedAt?:string }
export interface ConversationMessageResponse { conversationId:string; taskId:string; state:string; statusMessage:string }
export interface ConversationAttachment { name:string; type:string; size:number; contentBase64?:string }
export interface ConversationTopic { id:string; workspaceId:string; projectId:string; title:string; archived:boolean; createdAt:string; updatedAt:string }
export interface ConversationHistoryMessage { id:string; conversationId:string; role:'user'|'assistant'; content:string; taskId?:string; sequence:number; createdAt:string }
export interface WorkspaceOption { id:string; name:string }
export interface ProjectOption { id:string; name:string; projectId?:string; slug?:string }
export interface LocalProjectOption extends ProjectOption { localPath:string; normalizedPath?:string; mappedAt?:string }
export interface WikiDocument { id:string; title:string; content?:string; updatedAt?:string; source?:string }
export interface WikiImportRequest { title:string; content:string }
export interface AstraEvolutionProfileDto { level:number; xp:number; stage:string; activeSkill:'core'|'voice'|'code'|'browser'|'image'|'knowledge'|'review'; pet:string; activeItem:string; updatedAt?:string }
export interface AstraEvolutionEventDto extends TaskScope { skill:AstraEvolutionProfileDto['activeSkill']; xp:number; evidenceReference:string }
export interface AstraInterviewOptionDto { value:string; label:string; description:string }
export interface AstraInterviewSessionDto { id:string; state:string; topic:string; question:{ id:string; prompt:string; reason:string; required:boolean; options:AstraInterviewOptionDto[] }; answer?:string }
export interface CodexTaskDecisionRequest { taskId:string; decision:'Approve'|'Reject'; codexClientId:string; correlationId:string; reason?:string }
export type ProviderKind = 'codex-local' | 'antigravity-cli' | 'groq' | 'gemini' | 'claude'
export interface ProviderConfiguration {
  id:ProviderKind
  label?:string
  enabled:boolean
  configured:boolean
  model?:string
  endpoint?:string
  isDefault?:boolean
  status?:'ready' | 'not_configured' | 'error'
  message?:string
  heartbeatAt?:string
}
export interface ProviderConnectionInput { model:string; endpoint:string; apiKey?:string; enabled:boolean; isDefault?:boolean }
export type ApprovalActionType = 'permission' | 'skill' | 'mcp' | 'dependency' | 'code' | 'deploy'
export type ApprovalStatus = 'pending' | 'approved' | 'rejected' | 'expired' | 'revoked'
export interface ApprovalDecision { id:string; approvalRequestId:string; status:Exclude<ApprovalStatus,'pending'>; actionHash:string; actor:string; reason:string; rollbackReference?:string; decidedAt:string }
export interface ApprovalRequest {
  id:string; workspaceId:string; projectId:string; traceId?:string; correlationId?:string
  actionType:ApprovalActionType; actionHash:string; target:string; status:ApprovalStatus
  actor:string; reason?:string; rollbackReference?:string; createdAt:string; updatedAt:string
  decisions:ApprovalDecision[]
}
export interface ApprovalCreateInput { actionType:ApprovalActionType; actionHash:string; target:string; actor:string; reason?:string; rollbackReference?:string; traceId?:string; correlationId?:string; idempotencyKey?:string }
export interface ApprovalDecisionInput { status:Exclude<ApprovalStatus,'pending'>; actionHash:string; actor:string; reason:string; rollbackReference?:string }
export interface ResearchSession { id:string; workspaceId:string; projectId:string; traceId:string; keywords:string[]; state:'queued'|'researching'|'completed'|'failed'; signalCount:number; conclusion?:string; error?:string; createdAt:string; updatedAt:string; retryOf?:string }
export function findConversationTask(taskId:string, history:ConversationHistoryMessage[]):ApiTask|undefined {
  const assistant = [...history].reverse().find(item => item.role === 'assistant' && item.taskId === taskId)
  return assistant ? { id: taskId, state: 'passed', report: assistant.content } : undefined
}
export function isConversationResultReady(task:ApiTask):boolean {
  const state=task.state.toLowerCase()
  // A worker/provider error is terminal for this conversation. Do not keep the
  // typing indicator alive until the lease timeout while the task is `fixing`.
  if (task.report?.includes('worker-error=') || task.report?.includes('provider_') || task.report?.includes('permission-required:')) return true
  return ['passed','blocked','failed','completed'].includes(state) || (state === 'waiting_codex' && Boolean(task.report?.trim()))
}
export function conversationReportText(report?:string):string {
  if(!report?.trim()) return 'Astra đã xử lý xong nhưng không trả về nội dung.'
  const lines=report.split(/\r?\n/)
    .map(line => line.replace(/^stdout=/i,'').trim())
    .filter(line => line && !/^route=/i.test(line) && !/^worker=/i.test(line) && !/^ROUTE:\s*(AGY|CODEX)$/i.test(line))
    .map(repairMojibake)
  const counts = new Map<string, number>()
  for (const line of lines) counts.set(line, (counts.get(line) ?? 0) + 1)
  const emitted = new Set<string>()
  const compacted:string[] = []
  for (const line of lines) {
    if (counts.get(line)! > 3) {
      if (emitted.has(line)) continue
      emitted.add(line)
      compacted.push(`${line} (lặp ${counts.get(line)} lần)`)
    } else compacted.push(line)
  }
  const bounded = compacted.length > 180
    ? [...compacted.slice(0, 120), `… đã thu gọn ${compacted.length - 150} dòng output …`, ...compacted.slice(-30)]
    : compacted
  return bounded.join('\n').trim() || repairMojibake(report.trim())
}
const cp437Extended = 'ÇüéâäàåçêëèïîìÄÅÉæÆôöòûùÿÖÜ¢£¥₧ƒáíóúñÑªº¿⌐¬½¼¡«»░▒▓│┤╡╢╖╕╣║╗╝╜╛┐└┴┬├─┼╞╟╚╔╩╦╠═╬╧╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀αßΓπΣσµτΦΘΩδ∞φε∩≡±≥≤⌠⌡÷≈°∙·√ⁿ²■ '
function decodeCp437Utf8(value:string):string {
  if (!/[┌-╬░-▓ß]/u.test(value)) return value
  const bytes:number[] = []
  for (const char of value) {
    const code = char.codePointAt(0)!
    if (code < 128) { bytes.push(code); continue }
    const index = cp437Extended.indexOf(char)
    if (index < 0) return value
    bytes.push(index + 128)
  }
  const decoded = new TextDecoder('utf-8', { fatal: false }).decode(Uint8Array.from(bytes))
  return decoded.includes('\uFFFD') ? value : decoded
}
/** Repair UTF-8 bytes that were decoded once or more through a Windows code page. */
export function repairMojibake(value:string):string {
  let current=decodeCp437Utf8(value)
  const legacy:Record<string,string> = {
    '\u00e2\u201d\u201e\u2014':'ô',
    '\u00e2\u201d\u201e\u00a0':'ô',
    '\u00e2\u201d\u201d\u00a0':'à',
    '\u00c3\u00a0':'à',
    '\u00c3\u00a1':'á',
    '\u00c3\u00a2':'â',
    '\u00c3\u00a3':'ã',
    '\u00c3\u00a8':'è',
    '\u00c3\u00a9':'é',
    '\u00c3\u00aa':'ê',
    '\u00c3\u00ac':'ì',
    '\u00c3\u00b2':'ò',
    '\u00c3\u00b3':'ó',
    '\u00c3\u00b4':'ô',
    '\u00c3\u00ba':'ú',
    '\u00c3\u00b9':'ù',
    '\u00c3\u00bb':'û',
    '\u00c3\u00bd':'ý',
    '\u00c3\u0083':'ã',
    '\u00c3\u0082':'â',
    '├┤':'ô',
    '├á':'à',
    'ï¿½':'…'
  }
  for(const [bad,good] of Object.entries(legacy)) current=current.split(bad).join(good)
  for(let pass=0; pass<4; pass++) {
    if(!/[\u00c3\u00c2\u00e2\u00df\u00ef]/u.test(current)) break
    const bytes=Uint8Array.from(current, char => char.codePointAt(0)! <= 255 ? char.codePointAt(0)! : 63)
    const decoded=new TextDecoder('utf-8',{fatal:false}).decode(bytes)
    if(decoded === current || decoded.includes('\uFFFD') && !current.includes('\uFFFD')) break
    current=decoded
  }
  return current
}
function apiUrl(base:string,path:string):URL { return new URL(`${base}${path}`, globalThis.location?.origin ?? 'http://localhost') }
function idempotencyKey():string {
  if(typeof globalThis.crypto?.randomUUID === 'function') return globalThis.crypto.randomUUID()
  return `astra-${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`
}
export async function approvalActionHash(scope:TaskScope, actionType:ApprovalActionType, target:string):Promise<string> {
  if(!scope.workspaceId || !scope.projectId || !actionType || !target.trim()) throw new Error('missing_approval_action')
  if(!globalThis.crypto?.subtle) throw new Error('crypto_subtle_unavailable')
  const canonical=`v1|${scope.workspaceId.trim()}|${scope.projectId.trim()}|${actionType}|${target.trim()}`
  const digest=await globalThis.crypto.subtle.digest('SHA-256',new TextEncoder().encode(canonical))
  return Array.from(new Uint8Array(digest),byte=>byte.toString(16).padStart(2,'0')).join('')
}
async function readJson<T>(response:Response):Promise<T> {
  if(!response.ok) throw new Error(`http_${response.status}`)
  return await response.json() as T
}
export function createBrainClient(baseUrl:string){
  const base=baseUrl.replace(/\/$/,'')
  return {
  async listWorkspaces(signal?:AbortSignal):Promise<WorkspaceOption[]>{
    const response=await fetch(apiUrl(base,'/api/v1/workspaces'),{signal})
    const body=await readJson<{workspaces?:WorkspaceOption[]}>(response); return body.workspaces ?? []
  },
  async getAstraEvolution(signal?:AbortSignal):Promise<AstraEvolutionProfileDto>{
    const response=await fetch(apiUrl(base,'/api/v1/astra/evolution'),{signal}); const body=await readJson<{profile?:AstraEvolutionProfileDto}>(response)
    if(!body.profile) throw new Error('astra_profile_missing'); return body.profile
  },
  async recordAstraEvolution(event:AstraEvolutionEventDto,signal?:AbortSignal):Promise<AstraEvolutionProfileDto>{
    const response=await fetch(apiUrl(base,'/api/v1/astra/evolution/events'),{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':idempotencyKey()},body:JSON.stringify(event),signal})
    const body=await readJson<{profile?:AstraEvolutionProfileDto}>(response); if(!body.profile) throw new Error('astra_profile_missing'); return body.profile
  },
  async researchAstra(keywords:string[]=[],signal?:AbortSignal):Promise<{signals:number;item?:unknown;profile:AstraEvolutionProfileDto}>{
    const response=await fetch(apiUrl(base,'/api/v1/astra/research'),{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({keywords}),signal})
    return await readJson(response)
  },
  async getActiveInterview(scope:TaskScope,signal?:AbortSignal):Promise<AstraInterviewSessionDto|null>{
    const url=apiUrl(base,'/api/v1/astra/interviews/active'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); const body=await readJson<{session?:AstraInterviewSessionDto|null}>(response); return body.session ?? null
  },
  async answerInterview(scope:TaskScope,id:string,answer:string,signal?:AbortSignal):Promise<AstraInterviewSessionDto>{
    const response=await fetch(`${base}/api/v1/astra/interviews/${encodeURIComponent(id)}/answers`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':idempotencyKey()},body:JSON.stringify({...scope,answer}),signal})
    const body=await readJson<{session?:AstraInterviewSessionDto}>(response); if(!body.session) throw new Error('interview_session_missing'); return body.session
  },
  async listProjects(workspaceId:string, signal?:AbortSignal):Promise<ProjectOption[]>{
    if(!workspaceId.trim()) throw new Error('missing_workspace')
    const response=await fetch(apiUrl(base,`/api/v1/workspaces/${encodeURIComponent(workspaceId)}/projects`),{signal})
    const body=await readJson<{projects?:ProjectOption[]}>(response); return body.projects ?? []
  },
  async listLocalProjects(root:string, signal?:AbortSignal):Promise<LocalProjectOption[]>{
    const url=apiUrl(base,'/api/v1/local/projects'); url.searchParams.set('root',root)
    const body=await readJson<{projects?:LocalProjectOption[]}>(await fetch(url,{signal})); return body.projects ?? []
  },
  async listConversations(scope:TaskScope, query='', includeArchived=false, signal?:AbortSignal):Promise<ConversationTopic[]>{
    const url=apiUrl(base,'/api/v1/conversations'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    if(query.trim()) url.searchParams.set('q',query.trim()); if(includeArchived) url.searchParams.set('includeArchived','true')
    const body=await readJson<{conversations?:ConversationTopic[]}>(await fetch(url,{signal})); return body.conversations ?? []
  },
  async getConversationMessages(scope:TaskScope,id:string,signal?:AbortSignal):Promise<ConversationHistoryMessage[]>{
    const url=apiUrl(base,`/api/v1/conversations/${encodeURIComponent(id)}/messages`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const body=await readJson<{messages?:ConversationHistoryMessage[]}>(await fetch(url,{signal})); return body.messages ?? []
  },
  async updateConversation(scope:TaskScope,id:string,update:{title?:string;archived?:boolean},signal?:AbortSignal):Promise<ConversationTopic>{
    const response=await fetch(`${base}/api/v1/conversations/${encodeURIComponent(id)}`,{method:'PATCH',headers:{'Content-Type':'application/json'},body:JSON.stringify({...scope,...update}),signal})
    const body=await readJson<{conversation?:ConversationTopic}>(response); if(!body.conversation) throw new Error('conversation_missing'); return body.conversation
  },
  async mapLocalProject(workspaceId:string, project:LocalProjectOption, signal?:AbortSignal):Promise<LocalProjectOption>{
    if(!workspaceId.trim()) throw new Error('missing_workspace')
    const response=await fetch(`${base}/api/v1/local/projects/map`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({workspaceId,localPath:project.localPath,name:project.name}),signal})
    const body=await readJson<{project?:LocalProjectOption}>(response); if(!body.project) throw new Error('project_mapping_missing'); return body.project
  },
  async listWikiDocuments(scope:TaskScope, query?:string, signal?:AbortSignal):Promise<WikiDocument[]>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=apiUrl(base,'/api/v1/knowledge/documents'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId); url.searchParams.set('limit','100')
    if(query?.trim()) url.searchParams.set('q',query.trim())
    const response=await fetch(url,{signal}); const body=await readJson<{documents?:WikiDocument[]}>(response); return body.documents ?? []
  },
  async getWikiDocument(scope:TaskScope, id:string, signal?:AbortSignal):Promise<WikiDocument>{
    const url=apiUrl(base,`/api/v1/knowledge/documents/${encodeURIComponent(id)}`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); const body=await readJson<{document?:WikiDocument}>(response); if(!body.document) throw new Error('document_missing'); return body.document
  },
  async importWikiDocument(scope:TaskScope, request:WikiImportRequest, signal?:AbortSignal):Promise<WikiDocument>{
    const response=await fetch(`${base}/api/v1/knowledge/documents/import`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':idempotencyKey()},body:JSON.stringify({...request,workspaceId:scope.workspaceId,projectId:scope.projectId}),signal})
    const body=await readJson<{document?:WikiDocument}>(response); if(!body.document) throw new Error('document_missing'); return body.document
  },
  async listProviders(scope:TaskScope, signal?:AbortSignal):Promise<ProviderConfiguration[]>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=apiUrl(base,'/api/v1/providers'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); const body=await readJson<{providers?:ProviderConfiguration[]}>(response); return body.providers ?? []
  },
  async resolveYouTube(query:string,signal?:AbortSignal):Promise<{videoId:string;embedUrl:string}>{
    const url=apiUrl(base,'/api/v1/media/youtube/resolve');url.searchParams.set('q',query)
    return await readJson(await fetch(url,{signal}))
  },
  async saveProvider(provider:ProviderConfiguration, signal?:AbortSignal):Promise<ProviderConfiguration>{
    const response=await fetch(`${base}/api/v1/providers`,{method:'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify(provider),signal})
    const body=await readJson<{provider?:ProviderConfiguration}>(response); return body.provider ?? provider
  },
  async testProvider(id:ProviderKind, scope:TaskScope, signal?:AbortSignal):Promise<ProviderConfiguration>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=apiUrl(base,`/api/v1/providers/${encodeURIComponent(id)}/test`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{method:'POST',signal})
    const body=await readJson<{provider?:ProviderConfiguration}>(response); if(!body.provider) throw new Error('provider_missing'); return body.provider
  },
  async configureProvider(id:ProviderKind, input:ProviderConnectionInput, signal?:AbortSignal):Promise<ProviderConfiguration>{
    const response=await fetch(`${base}/api/v1/providers/${encodeURIComponent(id)}/configure`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(input),signal})
    const body=await readJson<{provider?:ProviderConfiguration & {apiKey?:unknown}}>(response); if(!body.provider) throw new Error('provider_missing')
    const { apiKey: _, ...provider }=body.provider
    return provider
  },
  async listApprovals(scope:TaskScope, status?:ApprovalStatus, signal?:AbortSignal):Promise<ApprovalRequest[]>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=apiUrl(base,'/api/v1/approvals'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId); if(status) url.searchParams.set('status',status)
    const body=await readJson<{approvals?:ApprovalRequest[]}>(await fetch(url,{signal})); return body.approvals ?? []
  },
  async listResearchSessions(scope:TaskScope, signal?:AbortSignal):Promise<ResearchSession[]> {
    const url=apiUrl(base,'/api/v1/astra/research/sessions'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const body=await readJson<{sessions?:ResearchSession[]}>(await fetch(url,{signal})); return body.sessions ?? []
  },
  async getApproval(scope:TaskScope,id:string,signal?:AbortSignal):Promise<ApprovalRequest>{
    if(!scope.workspaceId || !scope.projectId || !id.trim()) throw new Error('missing_scope')
    const url=apiUrl(base,`/api/v1/approvals/${encodeURIComponent(id)}`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const body=await readJson<{approval?:ApprovalRequest}>(await fetch(url,{signal})); if(!body.approval) throw new Error('approval_missing'); return body.approval
  },
  async createApproval(scope:TaskScope,input:ApprovalCreateInput,signal?:AbortSignal):Promise<ApprovalRequest>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const { idempotencyKey: stableKey, ...payload } = input
    const response=await fetch(`${base}/api/v1/approvals`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':stableKey || idempotencyKey()},body:JSON.stringify({...payload,...scope}),signal})
    const body=await readJson<{approval?:ApprovalRequest}>(response); if(!body.approval) throw new Error('approval_missing'); return body.approval
  },
  async decideApproval(scope:TaskScope,id:string,input:ApprovalDecisionInput,signal?:AbortSignal):Promise<ApprovalRequest>{
    if(!scope.workspaceId || !scope.projectId || !id.trim()) throw new Error('missing_scope')
    const response=await fetch(`${base}/api/v1/approvals/${encodeURIComponent(id)}/decisions`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':idempotencyKey()},body:JSON.stringify({...input,...scope}),signal})
    const body=await readJson<{approval?:ApprovalRequest}>(response); if(!body.approval) throw new Error('approval_missing'); return body.approval
  },
  async listTasks(scope:TaskScope, signal?:AbortSignal):Promise<ApiTask[]>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=apiUrl(base,'/api/v1/tasks'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); const body=await readJson<{tasks?:ApiTask[]}>(response); return body.tasks ?? []
  }, async getRuntimeSummary(scope:TaskScope, signal?:AbortSignal):Promise<RuntimeSummary>{
    const url=apiUrl(base,'/api/v1/runtime/summary'); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    return await readJson<RuntimeSummary>(await fetch(url,{signal}))
  }, async getTask(scope:TaskScope, taskId:string, signal?:AbortSignal):Promise<ApiTask>{
    const url=apiUrl(base,`/api/v1/tasks/${taskId}`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); const body=await readJson<{task?:ApiTask}>(response); if(!body.task) throw new Error('task_missing'); return body.task
  }, async approveTaskPermission(scope:TaskScope, taskId:string, permission:string, actionHash:string, signal?:AbortSignal):Promise<void>{
    const response=await fetch(`${base}/api/v1/tasks/${encodeURIComponent(taskId)}/permissions/approve`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':`permission-grant-${taskId}-${actionHash}`},body:JSON.stringify({...scope,permission,actionHash}),signal}); await readJson(response)
  }, async retryTask(scope:TaskScope, taskId:string, signal?:AbortSignal):Promise<void>{
    const response=await fetch(`${base}/api/v1/tasks/${encodeURIComponent(taskId)}/retry`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(scope),signal}); await readJson(response)
  }, async decideCodexTask(scope:TaskScope, request:CodexTaskDecisionRequest, signal?:AbortSignal):Promise<void>{
    const payload = { ...request, workspaceId: scope.workspaceId, projectId: scope.projectId }
    const response=await fetch(`${base}/api/v1/tasks/${encodeURIComponent(request.taskId)}/codex-decision`,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload),signal}); await readJson(response)
  }, async sendMessage(scope:TaskScope, message:string, conversationId?:string, signal?:AbortSignal, provider?:string, attachment?:ConversationAttachment):Promise<ConversationMessageResponse>{
    const response=await fetch(`${base}/api/v1/conversations/messages`,{method:'POST',headers:{'Content-Type':'application/json','Idempotency-Key':idempotencyKey()},body:JSON.stringify({message,workspaceId:scope.workspaceId,projectId:scope.projectId,conversationId,provider,attachment}),signal})
    return await readJson<ConversationMessageResponse>(response)
  }}
}
