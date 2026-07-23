import type { AstraSkillId } from './astraSkillArmor'

export const ASTRA_SKILL_ACTIVATED_EVENT = 'astra:skill-activated'

export function activateAstraSkill(skill: AstraSkillId, target: EventTarget = window): void {
  target.dispatchEvent(new CustomEvent<AstraSkillId>(ASTRA_SKILL_ACTIVATED_EVENT, { detail: skill }))
}

export function onAstraSkillActivated(
  listener: (skill: AstraSkillId) => void,
  target: EventTarget = window,
): () => void {
  const handler = (event: Event) => listener((event as CustomEvent<AstraSkillId>).detail)
  target.addEventListener(ASTRA_SKILL_ACTIVATED_EVENT, handler)
  return () => target.removeEventListener(ASTRA_SKILL_ACTIVATED_EVENT, handler)
}
