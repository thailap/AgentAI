import { mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import AstraApproveEnhancePanel from './AstraApproveEnhancePanel.vue'
import type { ApprovalRequest } from '../api/brainClient'

describe('AstraApproveEnhancePanel', () => {
  it('renders durable pending approvals and emits a scoped decision intent', async () => {
    const approvals: ApprovalRequest[] = [{
      id: 'approval-1', workspaceId: 'w1', projectId: 'agentai', actionType: 'skill',
      actionHash: 'a'.repeat(64), target: 'nanobot-skill', status: 'pending', actor: 'astra',
      reason: 'Cần cài cho workflow', createdAt: '2026-07-22T10:00:00Z', updatedAt: '2026-07-22T10:00:00Z', decisions: [],
    }]
    const wrapper = mount(AstraApproveEnhancePanel, { props: { permissionTasks: [], blockedTasks: [], approvals, loadingApprovals: false, approvalError: '' } })

    expect(wrapper.text()).toContain('nanobot-skill')
    expect(wrapper.text()).toContain('Cần cài cho workflow')
    await wrapper.get('[data-approve-request="approval-1"]').trigger('click')

    expect(wrapper.emitted('decideApproval')?.[0]).toEqual(['approval-1', 'approved'])
  })

  it('disables every decision for the row while its request is submitting', () => {
    const approvals: ApprovalRequest[] = [{
      id: 'approval-1', workspaceId: 'w1', projectId: 'agentai', actionType: 'skill',
      actionHash: 'a'.repeat(64), target: 'nanobot-skill', status: 'pending', actor: 'astra',
      createdAt: '2026-07-22T10:00:00Z', updatedAt: '2026-07-22T10:00:00Z', decisions: [],
    }]
    const wrapper = mount(AstraApproveEnhancePanel, { props: { permissionTasks: [], blockedTasks: [], approvals, loadingApprovals: false, approvalError: '', submittingApprovalId: 'approval-1' } })

    const buttons = wrapper.findAll('.approve-actions button')
    expect(buttons).toHaveLength(2)
    expect(buttons.every(button => button.attributes('disabled') !== undefined)).toBe(true)
    expect(wrapper.text()).toContain('Đang lưu…')
  })

  it('shows real approval loading and failure state without fake records', () => {
    const loading = mount(AstraApproveEnhancePanel, { props: { permissionTasks: [], blockedTasks: [], approvals: [], loadingApprovals: true, approvalError: '' } })
    expect(loading.text()).toContain('Đang tải yêu cầu phê duyệt')
    const failed = mount(AstraApproveEnhancePanel, { props: { permissionTasks: [], blockedTasks: [], approvals: [], loadingApprovals: false, approvalError: 'approval_api_unavailable' } })
    expect(failed.text()).toContain('approval_api_unavailable')
    expect(failed.findAll('[data-approval-row]')).toHaveLength(0)
  })

  it('emits approve and retry actions for permission tasks', async () => {
    const tasks = [
      { id: 't1', state: 'blocked', title: 'blocked', report: 'permission-required:unsandboxed', text: '', createdAt: '2026-01-01T00:00:00Z', workerId: 'w1' }
    ]
    const wrapper = mount(AstraApproveEnhancePanel, {
      props: {
        permissionTasks: tasks,
        blockedTasks: [], approvals: [], loadingApprovals: false, approvalError: '',
      },
      attrs: {
        onOpenPermission: vi.fn(),
        onRetryTask: vi.fn(),
      },
    })
    await wrapper.get('button').trigger('click')
    expect(wrapper.emitted('openPermission')?.[0]?.[0]).toBe('t1')
  })

  it('renders blocked tasks section', () => {
    const tasks = [
      { id: 't2', state: 'waiting_codex', title: 'Waiting', text: '', createdAt: '2026-01-01T00:00:00Z' },
    ]
    const wrapper = mount(AstraApproveEnhancePanel, { props: { permissionTasks: [], blockedTasks: tasks, approvals: [], loadingApprovals: false, approvalError: '' } })
    expect(wrapper.text()).toContain('Blocked / can thiệp')
    expect(wrapper.findAll('button').length).toBeGreaterThan(0)
  })
})
