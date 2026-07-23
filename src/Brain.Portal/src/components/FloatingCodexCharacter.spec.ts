import { mount } from '@vue/test-utils'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import FloatingCodexCharacter from './FloatingCodexCharacter.vue'
import { FLOATING_CHARACTER_POSITION_KEY } from './floatingCharacterPosition'

describe('FloatingCodexCharacter', () => {
  beforeEach(() => {
    localStorage.clear()
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify({ profile: { level: 5, xp: 40, stage: 'Neural Grid', activeSkill: 'core', pet: 'Nova', activeItem: 'Core Halo' } }), { status: 200 })))
  })

  it('restores its saved position and can reset to the screen corner', async () => {
    localStorage.setItem(FLOATING_CHARACTER_POSITION_KEY, JSON.stringify({ x: 100, y: 120 }))
    const wrapper = mount(FloatingCodexCharacter, { global: { stubs: { CodexCharacter3D: true } } })
    await wrapper.vm.$nextTick()
    const widget = wrapper.get('[data-testid="codex-character-widget"]')
    expect(widget.attributes('style')).toContain('left: 100px')
    expect(widget.attributes('style')).toContain('top: 120px')
    await wrapper.get('[aria-label="Đưa nhân vật về góc phải"]').trigger('click')
    expect(widget.attributes('style')).not.toContain('left: 100px')
  })

  it('can minimize without removing the drag handle', async () => {
    const wrapper = mount(FloatingCodexCharacter, { global: { stubs: { CodexCharacter3D: true } } })
    await wrapper.get('[aria-label="Thu nhỏ nhân vật"]').trigger('click')
    expect(wrapper.get('[data-testid="codex-character-widget"]').classes()).toContain('minimized')
    expect(wrapper.get('[data-testid="character-drag-handle"]').element).toBeTruthy()
  })

  it('equips skill automatically and exposes evolution without a selector', async () => {
    const wrapper = mount(FloatingCodexCharacter, { global: { stubs: { CodexCharacter3D: true } } })
    window.dispatchEvent(new CustomEvent('astra:skill-activated', { detail: 'code' }))
    await wrapper.vm.$nextTick()
    expect(wrapper.text()).toContain('ASTRA')
    expect(wrapper.getComponent({ name: 'CodexCharacter3D' }).props('activeSkill')).toBe('code')
    expect(wrapper.find('select').exists()).toBe(false)
  })
})
