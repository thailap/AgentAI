import { onMounted, onUnmounted, ref } from 'vue'
import { createBrainClient, type ApiTask, type TaskScope } from '../api/brainClient'
export function useLiveTasks(baseUrl:string|undefined, scope:TaskScope|undefined){
  const tasks=ref<ApiTask[]>([]); const loading=ref(false); const error=ref<string>(); const offline=ref(!baseUrl || !scope?.workspaceId || !scope.projectId); const controller=ref<AbortController>()
  async function refresh(){ if(offline.value || !baseUrl || !scope)return; loading.value=true; error.value=undefined; controller.value=new AbortController(); try{ tasks.value=await createBrainClient(baseUrl).listTasks(scope,controller.value.signal) }catch(e){ if((e as Error).name!=='AbortError'){ error.value='Không thể kết nối Brain API'; offline.value=true }}finally{loading.value=false} }
  onMounted(refresh); onUnmounted(()=>controller.value?.abort()); return { tasks, loading, error, offline, refresh }
}
