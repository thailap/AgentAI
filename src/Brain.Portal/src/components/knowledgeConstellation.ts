export type KnowledgeNodeKind = 'brain' | 'wiki' | 'document' | 'question' | 'citation' | 'result'
export type KnowledgeNodeStatus = 'ready' | 'researching' | 'verified' | 'attention'

export interface KnowledgeConstellationNode {
  id: string
  label: string
  kind: KnowledgeNodeKind
  metric: string
  description?: string
  source?: string
  status?: KnowledgeNodeStatus
}

export interface KnowledgeConstellationFlow {
  id: string
  from: string
  to: string
  label: string
}

export interface KnowledgeConstellationModel {
  brain: Omit<KnowledgeConstellationNode, 'kind'>
  nodes: KnowledgeConstellationNode[]
  flows: KnowledgeConstellationFlow[]
}

export interface KnowledgeConstellationSnapshot {
  readonly brain: Readonly<KnowledgeConstellationNode>
  readonly nodes: readonly Readonly<KnowledgeConstellationNode>[]
  readonly flows: readonly Readonly<KnowledgeConstellationFlow>[]
}

export const MAX_CONSTELLATION_NODES = 18

export function normalizeKnowledgeConstellation(model: KnowledgeConstellationModel): KnowledgeConstellationSnapshot {
  if (!model.brain.id.trim()) throw new Error('Brain id is required')
  const brain: KnowledgeConstellationNode = Object.freeze({ ...model.brain, kind: 'brain' })
  const seen = new Set([brain.id])
  const nodes = model.nodes
    .filter(node => node.id.trim().length > 0 && !seen.has(node.id) && (seen.add(node.id), true))
    .slice(0, MAX_CONSTELLATION_NODES)
    .map(node => Object.freeze({ ...node }))
  const ids = new Set([brain.id, ...nodes.map(node => node.id)])
  const flowIds = new Set<string>()
  const flows = model.flows
    .filter(flow => flow.id.trim().length > 0 && !flowIds.has(flow.id) && ids.has(flow.from) && ids.has(flow.to) && (flowIds.add(flow.id), true))
    .map(flow => Object.freeze({ ...flow }))

  return Object.freeze({ brain, nodes: Object.freeze(nodes), flows: Object.freeze(flows) })
}
