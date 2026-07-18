<script setup lang="ts">
import { ref } from 'vue'
import GalaxyShell from './components/GalaxyShell.vue'
import AgentConstellation from './components/AgentConstellation.vue'
import TaskOrbitCard from './components/TaskOrbitCard.vue'

const lastAction = ref('Ready for coordination')
const agents = [
  { name: 'Atlas', role: 'Planning and decomposition', status: 'Online', accent: 'cyan' as const },
  { name: 'Nova', role: 'Implementation lane', status: 'Online', accent: 'violet' as const },
  { name: 'Sentry', role: 'Verification and audit', status: 'Watching', accent: 'magenta' as const }
]
function retry() { lastAction.value = 'Retry requested · queued for the next run' }
</script>
<template>
  <GalaxyShell @navigate="(href) => { lastAction = `Navigated to ${href}` }">
    <section class="hero" aria-labelledby="page-title">
      <p class="eyebrow">Operations / Brain</p>
      <h1 id="page-title">Command deck</h1>
      <p class="lede">Coordinate agent work across your active project scope.</p>
      <span class="galaxy-mono action-note" role="status">{{ lastAction }}</span>
    </section>
    <div class="dashboard-grid">
      <AgentConstellation :agents="agents" />
      <section class="tasks" aria-labelledby="tasks-heading"><div class="section-head"><h2 id="tasks-heading">Task orbit</h2><span class="legend">Live queue</span></div><TaskOrbitCard title="Portal scaffold" state="Completed" detail="Vue shell and Galaxy tokens are ready." correlation-id="brain-portal-001" /><TaskOrbitCard title="API connection" state="Running" detail="Awaiting service contract handshake." /><TaskOrbitCard title="Smoke test" state="Error" detail="Browser session needs a retry." @retry="retry" /></section>
    </div>
  </GalaxyShell>
</template>
<style scoped>
.hero{margin-bottom:32px}.eyebrow{margin:0 0 8px;color:var(--galaxy-cyan);font-size:.75rem;letter-spacing:.12em;text-transform:uppercase}.hero h1{margin:0;font-size:clamp(2rem,4vw,3.4rem);letter-spacing:-.04em}.lede{color:var(--galaxy-text-muted);font-size:1.05rem;margin:12px 0 16px}.action-note{color:var(--galaxy-text-muted)}.dashboard-grid{display:grid;grid-template-columns:minmax(0,1.1fr) minmax(280px,.9fr);gap:24px}.tasks{display:grid;gap:12px;align-content:start}.section-head{display:flex;justify-content:space-between;align-items:center}.section-head h2{margin:0;font-size:1.1rem}.legend{color:var(--galaxy-text-muted);font-size:.8rem}@media(max-width:800px){.dashboard-grid{grid-template-columns:1fr}}
</style>
