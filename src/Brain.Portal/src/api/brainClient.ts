export interface TaskScope { workspaceId:string; projectId:string }
export interface ApiTask { id:string; state:string; text?:string; createdAt?:string }
export function createBrainClient(baseUrl:string){
  const base=baseUrl.replace(/\/$/,'')
  return { async listTasks(scope:TaskScope, signal?:AbortSignal):Promise<ApiTask[]>{
    if(!scope.workspaceId || !scope.projectId) throw new Error('missing_scope')
    const url=new URL(`${base}/api/v1/tasks`); url.searchParams.set('workspaceId',scope.workspaceId); url.searchParams.set('projectId',scope.projectId)
    const response=await fetch(url,{signal}); if(!response.ok) throw new Error(`http_${response.status}`)
    const body=await response.json() as { tasks?:ApiTask[] }; return body.tasks ?? []
  }}
}
