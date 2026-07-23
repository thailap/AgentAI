import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import AstraWorkflowCanvas from './AstraWorkflowCanvas.vue'

describe('AstraWorkflowCanvas', () => {
  it('renders loading state', () => {
    const wrapper = mount(AstraWorkflowCanvas, { props: { tasks: [], loading: true } })
    expect(wrapper.text()).toContain('Đang nạp dữ liệu workflow')
  })

  it('renders empty state when no tasks', () => {
    const wrapper = mount(AstraWorkflowCanvas, { props: { tasks: [], loading: false } })
    expect(wrapper.text()).toContain('Chưa có task workflow trong scope này.')
  })

  it('renders dependency nodes for tasks', () => {
    const tasks = [
      { id: 'task-1', state: 'queued', title: 'A', text: '' },
      { id: 'task-2', state: 'running', title: 'B', text: '' },
    ]
    const wrapper = mount(AstraWorkflowCanvas, { props: { tasks, loading: false } })
    const circles = wrapper.findAll('text')
    expect(circles.length).toBeGreaterThan(0)
  })
})
