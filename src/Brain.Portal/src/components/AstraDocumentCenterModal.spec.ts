import { mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import AstraDocumentCenterModal from './AstraDocumentCenterModal.vue'

const documents = [
  { id: '1', title: 'AGGROW Brain Wiki BRD.md', source: 'docs/AGGROW-Brain-Wiki-BRD.md' },
  { id: '2', title: 'Runtime evidence.md', source: 'evidence/live/runtime.md' },
  { id: '3', title: 'Architecture.md', source: 'docs/architecture.md' }
]

describe('AstraDocumentCenterModal', () => {
  it('renders accessible tabs and emits selected document', async () => {
    const wrapper = mount(AstraDocumentCenterModal, { props: { documents, selected: null, loading: false, error: '' } })
    expect(wrapper.get('[role="dialog"]').attributes('aria-modal')).toBe('true')
    expect(wrapper.text()).toContain('Wiki')
    await wrapper.get('button[data-document-id="3"]').trigger('click')
    expect(wrapper.emitted('select')?.[0]).toEqual(['3'])
  })

  it('shows BRD content in the viewer', async () => {
    const wrapper = mount(AstraDocumentCenterModal, { props: { documents, selected: null, loading: false, error: '' } })
    await wrapper.get('button[data-tab="brd"]').trigger('click')
    await wrapper.get('button[data-document-id="1"]').trigger('click')
    await wrapper.setProps({ selected: { ...documents[0], content: '# BRD\nRuntime requirements' } })
    expect(wrapper.get('.document-viewer').text()).toContain('Runtime requirements')
  })
})
