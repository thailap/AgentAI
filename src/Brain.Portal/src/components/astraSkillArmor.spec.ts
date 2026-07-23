import { describe, expect, it } from 'vitest'
import { ASTRA_SKILL_ARMORS, calculatePointerLook } from './astraSkillArmor'

describe('Astra Skill Armor registry', () => {
  it('defines reusable armor modules for every initial Astra skill', () => {
    expect(Object.keys(ASTRA_SKILL_ARMORS)).toEqual(['core', 'voice', 'code', 'browser', 'image', 'knowledge', 'review'])
    expect(ASTRA_SKILL_ARMORS.code.modules).toContain('visor')
    expect(ASTRA_SKILL_ARMORS.voice.modules).toContain('headset')
    expect(ASTRA_SKILL_ARMORS.review.modules).toContain('shield')
  })

  it('turns Astra toward the pointer instead of away from it', () => {
    const rect = { left: 0, top: 0, width: 200, height: 200 }
    expect(calculatePointerLook(200, 100, rect).y).toBeLessThan(0)
    expect(calculatePointerLook(100, 200, rect).x).toBeGreaterThan(0)
  })
})
