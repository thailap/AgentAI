import { describe, expect, it } from 'vitest'
import { backgroundForStage, normalizeAstraProfile } from './astraEvolution'

describe('Astra evolution presentation', () => {
  it('normalizes backend profile and computes xp progress', () => {
    const profile = normalizeAstraProfile({ level: 5, xp: 250, stage: 'Neural Grid', activeSkill: 'code', pet: 'Byte', activeItem: 'Byte Gauntlet' })
    expect(profile.level).toBe(5)
    expect(profile.xpProgress).toBe(50)
    expect(profile.pet).toBe('Byte')
  })

  it('maps every stage to a visual background', () => {
    expect(backgroundForStage('Core Chamber')).toBe('core')
    expect(backgroundForStage('Neural Grid')).toBe('neural')
    expect(backgroundForStage('Quantum Lab')).toBe('quantum')
    expect(backgroundForStage('Cosmic Command')).toBe('cosmic')
  })
})
