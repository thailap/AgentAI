<script setup lang="ts">
import { computed } from 'vue'
import type { ApiTask } from '../api/brainClient'

const props = defineProps<{
  tasks: ApiTask[]
  loading: boolean
  error?: string
}>()

const ordered = computed(() => [...props.tasks])
const hasDependencies = computed(() => ordered.value.length > 1)
</script>

<template>
  <section class="workflow-canvas" aria-live="polite">
    <p v-if="loading" class="workflow-empty">Đang nạp dữ liệu workflow…</p>
    <p v-else-if="error" class="workflow-empty">Lỗi nguồn dữ liệu workflow: {{ error }}</p>
    <p v-else-if="!ordered.length" class="workflow-empty">Chưa có task workflow trong scope này.</p>
    <svg v-else :viewBox="`0 0 ${Math.max(1, ordered.length) * 220} 180`" role="img" aria-label="Workflow graph">
      <defs>
        <marker id="wf-arrow" markerWidth="8" markerHeight="8" refX="6" refY="3" orient="auto" markerUnits="strokeWidth">
          <path d="M0,0 L6,3 L0,6" fill="none" stroke="#67e8f9" stroke-width="1.2"/>
        </marker>
      </defs>
      <g v-for="(task, index) in ordered" :key="task.id">
        <rect :x="20 + index * 210" y="45" width="180" height="70" rx="8"
              fill="#0f1f3c" stroke="#3b82f6" />
        <text x="30" :y="65" fill="#e5eefc" font-size="11">{{ task.id.slice(0, 8) }}</text>
        <text x="30" :y="85" fill="#9fb5d1" font-size="10">{{ task.state }}</text>
        <text x="30" y="105" fill="#9fb5d1" font-size="10">{{ task.state === 'waiting_codex' ? 'Codex' : 'Astra' }}</text>
        <rect v-if="index < ordered.length - 1" :x="204 + index * 210" y="76" width="6" height="6" fill="#67e8f9"/>
        <line
          v-if="hasDependencies && index < ordered.length - 1"
          :x1="200 + index * 210"
          x2="210 + index * 210"
          y1="78"
          y2="78"
          stroke="#67e8f9"
          stroke-width="1.5"
          marker-end="url(#wf-arrow)"
        />
      </g>
    </svg>
  </section>
</template>

<style scoped>
.workflow-canvas { height: 220px; padding: 10px; overflow: auto; background: #050f24; border-top: 1px solid #1e3359; }
.workflow-empty { margin: 0; padding: 24px 8px; color: #98a7c3; font-size: 12px; }
svg { width: 100%; height: 210px; }
</style>
