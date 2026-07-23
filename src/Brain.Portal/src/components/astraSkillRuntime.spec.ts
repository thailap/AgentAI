import { describe, expect, it, vi } from 'vitest'
import { activateAstraSkill, onAstraSkillActivated } from './astraSkillRuntime'

describe('Astra skill runtime events', () => {
  it('notifies the avatar when a real skill becomes active', () => {
    const target = new EventTarget()
    const listener = vi.fn()
    const unsubscribe = onAstraSkillActivated(listener, target)

    activateAstraSkill('browser', target)
    expect(listener).toHaveBeenCalledWith('browser')
    unsubscribe()
    activateAstraSkill('code', target)
    expect(listener).toHaveBeenCalledTimes(1)
  })
})
