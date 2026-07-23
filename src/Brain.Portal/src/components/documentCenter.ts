import type { WikiDocument } from '../api/brainClient'

export type DocumentTab = 'wiki' | 'brd' | 'evidence'

export function classifyDocument(document: Pick<WikiDocument, 'title' | 'source'>): DocumentTab {
  const value = `${document.title} ${document.source ?? ''}`.toLocaleLowerCase('vi')
  if (/\bbrd\b|business.requirement/.test(value)) return 'brd'
  if (/evidence|codex.review|acceptance|verification|report/.test(value)) return 'evidence'
  return 'wiki'
}

export function filterDocuments(documents: WikiDocument[], tab: DocumentTab, query: string): WikiDocument[] {
  const needle = query.trim().toLocaleLowerCase('vi')
  return documents.filter(document => classifyDocument(document) === tab)
    .filter(document => !needle || `${document.title} ${document.source ?? ''}`.toLocaleLowerCase('vi').includes(needle))
}
