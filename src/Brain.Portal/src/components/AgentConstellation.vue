<script setup lang="ts">
withDefaults(defineProps<{ agents: Array<{ name:string; role:string; status:string; accent?: 'cyan'|'violet'|'magenta' }> }>(), { agents: () => [] })
</script>
<template><section class="constellation" aria-labelledby="agent-heading"><div class="section-head"><div><p class="eyebrow">Coordination</p><h2 id="agent-heading">Agent constellation</h2></div><span class="legend">{{ agents.length }} agents</span></div><ul><li v-for="agent in agents" :key="agent.name" class="agent-row"><span class="agent-mark" :class="agent.accent || 'cyan'" aria-hidden="true">●</span><span><strong>{{ agent.name }}</strong><small>{{ agent.role }}</small></span><span class="status"><span aria-hidden="true">●</span>{{ agent.status }}</span></li></ul></section></template>
