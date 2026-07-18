<script setup lang="ts">
const nodes = [
  { id: 'astra', label: 'Astra Brain', sub: 'Coordinator', x: 50, y: 50, tone: 'violet' },
  { id: 'knowledge', label: 'Knowledge', sub: 'Context indexed', x: 18, y: 25, tone: 'cyan' },
  { id: 'agent', label: 'Agent lane', sub: '3 online', x: 82, y: 25, tone: 'magenta' },
  { id: 'evidence', label: 'Evidence', sub: 'Audit ready', x: 18, y: 75, tone: 'success' },
  { id: 'codex', label: 'Codex gate', sub: 'Awaiting hand-off', x: 82, y: 75, tone: 'warning' }
]
const links = [
  { x1: 50, y1: 50, x2: 18, y2: 25, label: 'Context sync', state: 'Healthy', tone: 'cyan' },
  { x1: 50, y1: 50, x2: 82, y2: 25, label: 'Delegation', state: '3 active', tone: 'magenta' },
  { x1: 50, y1: 50, x2: 18, y2: 75, label: 'Trace', state: 'Ready', tone: 'success' },
  { x1: 50, y1: 50, x2: 82, y2: 75, label: 'Review gate', state: 'Waiting', tone: 'warning' }
]
</script>
<template>
  <section class="network-panel" aria-labelledby="network-title">
    <div class="section-head"><div><p class="eyebrow">Topology / live scope</p><h2 id="network-title">Brain network</h2></div><span class="network-health"><i aria-hidden="true"></i> Connected</span></div>
    <div class="network-canvas" role="img" aria-label="Brain Network: Astra Brain connected to Knowledge, Agent lane, Evidence and Codex gate.">
      <svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true" focusable="false">
        <line v-for="link in links" :key="link.label" :x1="link.x1" :y1="link.y1" :x2="link.x2" :y2="link.y2" :class="`link-${link.tone}`" />
      </svg>
      <div v-for="node in nodes" :key="node.id" class="network-node" :class="[`node-${node.id}`, `tone-${node.tone}`]">
        <span class="node-icon" aria-hidden="true"></span><strong>{{ node.label }}</strong><small>{{ node.sub }}</small>
      </div>
      <div v-for="link in links" :key="`${link.label}-label`" class="link-label" :class="`label-${link.tone}`"><span>{{ link.label }}</span><small>{{ link.state }}</small></div>
    </div>
    <p class="network-hint">Select a lane to inspect its latest evidence and hand-off status.</p>
  </section>
</template>
<style scoped>
.network-panel{padding:24px;background:var(--galaxy-surface);border:1px solid var(--galaxy-border);border-radius:var(--radius-lg)}.section-head{display:flex;justify-content:space-between;align-items:flex-start}.section-head h2{margin:0;font-size:1.2rem}.eyebrow{margin:0 0 6px;color:var(--galaxy-cyan);font-size:.7rem;letter-spacing:.12em;text-transform:uppercase}.network-health{display:inline-flex;align-items:center;gap:7px;color:var(--galaxy-success);font-size:.75rem}.network-health i,.node-icon{display:block;width:8px;height:8px;border-radius:50%;background:currentColor;box-shadow:0 0 12px currentColor}.network-canvas{position:relative;min-height:360px;margin:16px -4px 0}.network-canvas svg{position:absolute;inset:28px 12% 28px;width:76%;height:calc(100% - 56px);overflow:visible}.network-canvas line{stroke-width:.45;stroke-dasharray:2 1;vector-effect:non-scaling-stroke}.link-cyan{stroke:var(--galaxy-cyan)}.link-magenta{stroke:var(--galaxy-magenta)}.link-success{stroke:var(--galaxy-success)}.link-warning{stroke:var(--galaxy-warning)}.network-node{position:absolute;transform:translate(-50%,-50%);display:grid;justify-items:center;gap:6px;min-width:104px;padding:12px 10px;background:var(--galaxy-surface-raised);border:1px solid currentColor;border-radius:var(--radius-md);text-align:center;color:var(--galaxy-text)}.network-node strong{font-size:.78rem}.network-node small{font-size:.68rem;color:var(--galaxy-text-muted)}.node-icon{width:11px;height:11px}.tone-violet{color:var(--galaxy-violet)}.tone-cyan{color:var(--galaxy-cyan)}.tone-magenta{color:var(--galaxy-magenta)}.tone-success{color:var(--galaxy-success)}.tone-warning{color:var(--galaxy-warning)}.node-astra{left:50%;top:50%;min-width:130px;padding:18px 12px;background:color-mix(in srgb,var(--galaxy-violet) 13%,var(--galaxy-surface-raised));}.node-knowledge{left:18%;top:16%}.node-agent{left:82%;top:16%}.node-evidence{left:18%;top:84%}.node-codex{left:82%;top:84%}.link-label{position:absolute;display:grid;gap:2px;font-size:.66rem;color:var(--galaxy-text-muted);background:var(--galaxy-surface);padding:3px 6px;border-radius:4px}.link-label small{font-size:.6rem;color:currentColor}.label-cyan{left:29%;top:27%;color:var(--galaxy-cyan)}.label-magenta{left:61%;top:27%;color:var(--galaxy-magenta)}.label-success{left:29%;top:67%;color:var(--galaxy-success)}.label-warning{left:61%;top:67%;color:var(--galaxy-warning)}.network-hint{margin:0;color:var(--galaxy-text-muted);font-size:.76rem}.network-panel :focus-visible{outline:2px solid var(--focus-ring);outline-offset:2px}@media(max-width:520px){.network-panel{padding:16px}.network-canvas{min-height:430px}.network-node{min-width:94px;padding:10px 7px}.node-astra{min-width:116px}.link-label{font-size:.6rem}.network-canvas svg{inset:34px 9% 34px;width:82%;height:calc(100% - 68px)}}@media(prefers-reduced-motion:reduce){.network-canvas *{transition:none!important;animation:none!important}}
</style>
