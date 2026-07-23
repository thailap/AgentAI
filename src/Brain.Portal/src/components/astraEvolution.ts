import type { AstraSkillId } from './astraSkillArmor'

export interface AstraEvolutionProfile {
  level: number
  xp: number
  xpProgress: number
  stage: string
  activeSkill: AstraSkillId
  pet: string
  activeItem: string
  updatedAt?: string
}

export function normalizeAstraProfile(value: Partial<AstraEvolutionProfile> | undefined): AstraEvolutionProfile {
  const level = Math.max(1, Number(value?.level) || 1)
  const xp = Math.max(0, Number(value?.xp) || 0)
  return {
    level,
    xp,
    xpProgress: Math.min(100, Math.round(xp / (level * 100) * 100)),
    stage: value?.stage || 'Core Chamber',
    activeSkill: value?.activeSkill || 'core',
    pet: value?.pet || 'Nova',
    activeItem: value?.activeItem || 'Core Halo',
    updatedAt: value?.updatedAt,
  }
}

export function backgroundForStage(stage: string): 'core' | 'neural' | 'quantum' | 'cosmic' {
  if (stage === 'Cosmic Command') return 'cosmic'
  if (stage === 'Quantum Lab') return 'quantum'
  if (stage === 'Neural Grid') return 'neural'
  return 'core'
}
