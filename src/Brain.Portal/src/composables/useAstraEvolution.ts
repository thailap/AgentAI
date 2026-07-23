import { onBeforeUnmount, onMounted, ref } from 'vue'
import { createBrainClient, type TaskScope } from '../api/brainClient'
import { normalizeAstraProfile } from '../components/astraEvolution'
import type { AstraSkillId } from '../components/astraSkillArmor'

export function useAstraEvolution(baseUrl = '/brain-api', scope?: TaskScope) {
  const profile = ref(normalizeAstraProfile(undefined))
  const loading = ref(true)
  const stale = ref(false)
  let timer: number | undefined
  const client = createBrainClient(baseUrl)

  async function refresh(): Promise<void> {
    try { profile.value = normalizeAstraProfile(await client.getAstraEvolution()); stale.value = false }
    catch { stale.value = true }
    finally { loading.value = false }
  }
  async function record(skill: AstraSkillId, xp = 10): Promise<void> {
    profile.value = { ...profile.value, activeSkill: skill }
    if (!scope) return
    try {
      profile.value = normalizeAstraProfile(await client.recordAstraEvolution({ skill, xp, evidenceReference: `ui://skill/${skill}`, ...scope }))
    } catch { stale.value = true }
  }
  onMounted(() => { void refresh(); timer = window.setInterval(refresh, 30_000) })
  onBeforeUnmount(() => { if (timer) window.clearInterval(timer) })
  return { profile, loading, stale, refresh, record }
}
