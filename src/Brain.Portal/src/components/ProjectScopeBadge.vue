<script setup lang="ts">
defineProps<{ label: string; scope?: string }>()
</script>
<template><span class="scope-badge" :aria-label="scope ? `${label}, scope ${scope}` : label"><span class="scope-dot" aria-hidden="true"></span>{{ label }}<small v-if="scope">· {{ scope }}</small></span></template>
<style scoped>.scope-badge{display:inline-flex;align-items:center;gap:8px;padding:6px 10px;border:1px solid var(--galaxy-border);border-radius:var(--radius-sm);color:var(--galaxy-text);font-size:.84rem;background:var(--galaxy-surface)}.scope-dot{width:7px;height:7px;border-radius:50%;background:var(--galaxy-cyan)}small{color:var(--galaxy-text-muted)}</style>

