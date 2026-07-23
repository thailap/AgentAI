export type AstraSkillId = 'core' | 'voice' | 'code' | 'browser' | 'image' | 'knowledge' | 'review'
export type AstraArmorModule = 'halo' | 'headset' | 'visor' | 'shoulders' | 'tool' | 'drone' | 'spectrum' | 'hologram' | 'shield'

export interface AstraSkillArmor {
  id: AstraSkillId
  label: string
  shortLabel: string
  accentToken: string
  modules: readonly AstraArmorModule[]
}

export const ASTRA_SKILL_ARMORS: Record<AstraSkillId, AstraSkillArmor> = {
  core: { id: 'core', label: 'Astra Core', shortLabel: 'CORE', accentToken: '--galaxy-cyan', modules: ['halo'] },
  voice: { id: 'voice', label: 'Voice Skill', shortLabel: 'VOICE', accentToken: '--galaxy-success', modules: ['headset', 'halo'] },
  code: { id: 'code', label: 'Code & Debug', shortLabel: 'CODE', accentToken: '--galaxy-cyan', modules: ['visor', 'shoulders', 'tool'] },
  browser: { id: 'browser', label: 'Browser Agent', shortLabel: 'BROWSER', accentToken: '--galaxy-warning', modules: ['visor', 'drone', 'halo'] },
  image: { id: 'image', label: 'Image Generation', shortLabel: 'IMAGE', accentToken: '--galaxy-violet', modules: ['spectrum', 'shoulders', 'halo'] },
  knowledge: { id: 'knowledge', label: 'Knowledge & Data', shortLabel: 'KNOWLEDGE', accentToken: '--galaxy-cyan', modules: ['hologram', 'visor'] },
  review: { id: 'review', label: 'Review & Security', shortLabel: 'REVIEW', accentToken: '--galaxy-violet', modules: ['shield', 'shoulders', 'visor'] },
}

export interface PointerRect { left: number; top: number; width: number; height: number }
export function calculatePointerLook(clientX: number, clientY: number, rect: PointerRect): { x: number; y: number } {
  const horizontal = (clientX - rect.left) / Math.max(rect.width, 1) - .5
  const vertical = (clientY - rect.top) / Math.max(rect.height, 1) - .5
  return { x: vertical * .18, y: -horizontal * .32 }
}
