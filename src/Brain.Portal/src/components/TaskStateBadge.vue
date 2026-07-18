<script setup lang="ts">
export type TaskState = 'queued'|'running'|'waiting_codex'|'fixing'|'blocked'|'completed'|'failed'
const props = defineProps<{ state: TaskState }>()
const labels: Record<TaskState,string> = { queued:'Đang xếp hàng', running:'Đang chạy', waiting_codex:'Chờ Codex', fixing:'Đang sửa', blocked:'Bị chặn', completed:'Đã hoàn tất', failed:'Thất bại' }
</script>
<template><span class="state-badge" :class="`state-${props.state}`" role="status"><span aria-hidden="true">●</span>{{ labels[props.state] }}</span></template>
<style scoped>.state-badge{display:inline-flex;align-items:center;gap:7px;padding:5px 9px;border:1px solid var(--galaxy-border);border-radius:var(--radius-sm);font:600 .68rem var(--font-mono);white-space:nowrap}.state-badge span{font-size:.55rem}.state-queued{color:var(--galaxy-text-muted)}.state-running{color:var(--galaxy-cyan)}.state-waiting_codex{color:var(--galaxy-violet)}.state-fixing{color:var(--galaxy-warning)}.state-blocked,.state-failed{color:var(--galaxy-danger)}.state-completed{color:var(--galaxy-success)}</style>
