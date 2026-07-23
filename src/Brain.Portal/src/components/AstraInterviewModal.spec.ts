import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import AstraInterviewModal from './AstraInterviewModal.vue'

const session = {
  id: 'i1', state: 'waiting_user', topic: 'nanobot-upgrade',
  question: { id: 'q1', prompt: 'Bạn muốn ưu tiên gì?', reason: 'Để Astra lập plan đúng trọng tâm.', required: true,
    options: [{ value: 'all', label: 'Đánh giá toàn diện', description: 'So sánh đầy đủ.' }] }
}

describe('AstraInterviewModal', () => {
  it('shows one question in an accessible dialog and requires a selection', async () => {
    const wrapper = mount(AstraInterviewModal, { props: { session, submitting: false } })
    expect(wrapper.get('[role="dialog"]').attributes('aria-modal')).toBe('true')
    expect(wrapper.text()).toContain('Bạn muốn ưu tiên gì?')
    expect(wrapper.get('button[type="submit"]').attributes()).toHaveProperty('disabled')
    await wrapper.get('input[value="all"]').setValue(true)
    expect(wrapper.get('button[type="submit"]').attributes()).not.toHaveProperty('disabled')
  })
})
