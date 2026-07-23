<script setup lang="ts">
export type TaskState = 'queued'|'running'|'waiting_codex'|'fixing'|'blocked'|'completed'|'failed'
const props=defineProps<{ state:TaskState }>()
const labels: Record<TaskState,string> = { queued:'Đang xếp hàng', running:'Đang chạy', waiting_codex:'Chờ Codex', fixing:'Đang sửa', blocked:'Bị chặn', completed:'Đã hoàn tất', failed:'Thất bại' }
</script>
<template><span class="state-badge" :class="`state-${props.state}`" role="status"><span aria-hidden="true">●</span>{{ labels[props.state] }}</span></template>
