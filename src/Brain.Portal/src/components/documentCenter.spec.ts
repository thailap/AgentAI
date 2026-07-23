import { describe, expect, it } from 'vitest'
import { classifyDocument, filterDocuments } from './documentCenter'

const docs = [
  { id: '1', title: 'AGGROW Brain Wiki BRD.md', source: 'docs/AGGROW-Brain-Wiki-BRD.md' },
  { id: '2', title: 'CR-025 approval evidence.md', source: 'evidence/live/result.md' },
  { id: '3', title: 'Architecture guide.md', source: 'docs/architecture.md' }
]

describe('documentCenter', () => {
  it('classifies BRD, evidence and wiki documents from real metadata', () => {
    expect(docs.map(classifyDocument)).toEqual(['brd', 'evidence', 'wiki'])
  })

  it('filters by tab and query without crossing categories', () => {
    expect(filterDocuments(docs, 'brd', 'brain').map(x => x.id)).toEqual(['1'])
    expect(filterDocuments(docs, 'evidence', '').map(x => x.id)).toEqual(['2'])
  })
})
