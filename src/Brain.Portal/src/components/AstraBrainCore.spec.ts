import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import AstraBrainCore from './AstraBrainCore.vue'

describe('AstraBrainCore', () => {
  it('renders an anatomical neural brain instead of a CSS sphere', () => {
    const wrapper = mount(AstraBrainCore, {
      global: { stubs: { BrainLines3D: true } },
    })

    const brain = wrapper.get('[data-testid="anatomical-brain"]')
    expect(brain.attributes('src')).toBe('/assets/brain-remove-bg.png')
    expect(wrapper.find('.brain-sphere').exists()).toBe(false)
    expect(wrapper.get('[role="img"]').attributes('aria-label')).toContain('hai bán cầu')
  })

  it('supports keyboard rotation, wheel zoom and reset', async () => {
    const wrapper = mount(AstraBrainCore, {
      global: { stubs: { BrainLines3D: true } },
    })
    const core = wrapper.get('[data-testid="interactive-brain-core"]')

    expect(core.attributes('tabindex')).toBe('0')
    await core.trigger('keydown', { key: 'ArrowRight' })
    expect(core.attributes('style')).toContain('--brain-rotate-y: 4deg')
    await core.trigger('wheel', { deltaY: -100 })
    expect(core.attributes('style')).toContain('--brain-zoom: 1.08')
    await core.trigger('dblclick')
    expect(core.attributes('style')).toContain('--brain-rotate-y: 0deg')
    expect(core.attributes('style')).toContain('--brain-zoom: 1')
  })
})
