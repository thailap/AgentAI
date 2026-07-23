import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import AstraSetupModal from './AstraSetupModal.vue'

const providers = [{ id: 'groq', label: 'Groq API', enabled: true, configured: true, status: 'ready', model: 'llama-3.3-70b-versatile' }] as const

describe('AstraSetupModal', () => {
  it('shows real provider readiness and emits connection test', async () => {
    const wrapper = mount(AstraSetupModal, { props: { providers: [...providers], testingProvider: '', micStatus: 'Chưa kiểm tra' } })
    expect(wrapper.get('[role="dialog"]').attributes('aria-modal')).toBe('true')
    expect(wrapper.text()).toContain('Groq API')
    await wrapper.get('button[data-test-provider="groq"]').trigger('click')
    expect(wrapper.emitted('testProvider')?.[0]).toEqual(['groq'])
  })

  it('shows the provider diagnostic when a real connection test fails', () => {
    const wrapper = mount(AstraSetupModal, { props: {
      providers: [{ ...providers[0], status: 'error', message: 'API key khong hop le' }],
      testingProvider: '',
      micStatus: 'Chua kiem tra',
    } })
    expect(wrapper.text()).toContain('API key khong hop le')
  })

  it('marks a healthy AGY diagnostic as ready instead of an error', () => {
    const wrapper = mount(AstraSetupModal, { props: {
      providers: [{ id: 'antigravity-cli', label: 'Antigravity CLI', enabled: true, configured: true, status: 'ready', message: 'AGY Host Worker sẵn sàng.' }],
      testingProvider: '',
      micStatus: 'Chưa kiểm tra',
    } })
    expect(wrapper.get('.provider-message').classes()).toContain('ready')
  })

  it('shows the server-observed heartbeat for the AGY Host Worker', () => {
    const wrapper = mount(AstraSetupModal, { props: {
      providers: [{ id: 'antigravity-cli', label: 'Antigravity CLI', enabled: true, configured: true, status: 'ready', heartbeatAt: '2026-07-22T10:00:00Z' }],
      testingProvider: '',
      micStatus: 'Chưa kiểm tra',
    } })

    expect(wrapper.get('[data-runner-heartbeat]').text()).toContain('Heartbeat')
  })

  it('offers a real retry action for a blocked AGY Host Worker', async () => {
    const wrapper = mount(AstraSetupModal, { props: {
      providers: [{ id: 'antigravity-cli', label: 'Antigravity CLI', enabled: false, configured: false, status: 'not_configured', message: 'AGY Host Worker chưa được bật.' }],
      testingProvider: '',
      micStatus: 'Chưa kiểm tra',
    } })

    const retry = wrapper.get('button[data-retry-runner="antigravity-cli"]')
    expect(retry.text()).toContain('Thử lại')
    await retry.trigger('click')
    expect(wrapper.emitted('testProvider')?.[0]).toEqual(['antigravity-cli'])
  })

  it('routes Skill and MCP installation through approval', async () => {
    const wrapper = mount(AstraSetupModal, { props: { providers: [...providers], testingProvider: '', micStatus: 'Mic đang hoạt động' } })
    await wrapper.get('button[data-section="adapter-mcp"]').trigger('click')
    await wrapper.get('input[name="packageName"]').setValue('nanobot-skill')
    await wrapper.get('button[data-request-approval]').trigger('click')
    expect(wrapper.emitted('requestApproval')?.[0]).toEqual(['nanobot-skill'])
  })

  it('edits a remote connection and submits the API key one-way', async () => {
    const wrapper = mount(AstraSetupModal, { props: { providers: [...providers], testingProvider: '', micStatus: 'Chua kiem tra' } })
    await wrapper.get('button[data-configure-provider="groq"]').trigger('click')
    const apiKey = ['gsk', 'test'].join('-')
    await wrapper.get('input[type="password"]').setValue(apiKey)
    await wrapper.get('form.connection-form').trigger('submit')
    expect(wrapper.emitted('configureProvider')?.[0]?.[0]).toBe('groq')
    expect(wrapper.emitted('configureProvider')?.[0]?.[1]).toMatchObject({ apiKey, enabled: true })
  })
})
