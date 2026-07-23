import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import AstraVoiceOrb from './AstraVoiceOrb.vue'

describe('AstraVoiceOrb', () => {
  it('moves from idle to listening and exposes an accessible live status', async () => {
    const wrapper = mount(AstraVoiceOrb, { props: { demoMode: true } })

    expect(wrapper.get('[role="status"]').text()).toContain('Chạm để nói')
    await wrapper.get('button').trigger('click')

    expect(wrapper.get('button').attributes('aria-pressed')).toBe('true')
    expect(wrapper.get('[role="status"]').text()).toContain('Đang nghe')
    expect(wrapper.emitted('start')).toHaveLength(1)
  })

  it('reports microphone availability independently from speech recognition', async () => {
    const stop = vi.fn()
    Object.defineProperty(navigator, 'mediaDevices', { configurable: true, value: { getUserMedia: vi.fn().mockResolvedValue({ getTracks: () => [{ stop }] }) } })
    const createAnalyser = () => ({ fftSize: 0, frequencyBinCount: 1, getByteFrequencyData: vi.fn() })
    const close = vi.fn()
    vi.stubGlobal('AudioContext', class { createAnalyser=createAnalyser; createMediaStreamSource(){ return { connect: vi.fn() } }; close=close })
    const wrapper = mount(AstraVoiceOrb)
    await wrapper.get('button').trigger('click'); await Promise.resolve(); await Promise.resolve()
    expect(wrapper.emitted('status')?.flat()).toContain('Mic OK · chưa có nhận dạng giọng nói')
    vi.unstubAllGlobals()
  })
})
