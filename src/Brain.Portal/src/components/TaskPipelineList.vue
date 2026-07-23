<script setup lang="ts">
import TaskStateBadge, { type TaskState } from './TaskStateBadge.vue'
export interface PipelineTask { id:string; title:string; state:TaskState; owner?:string; updatedAt?:string }
defineProps<{ tasks: PipelineTask[]; heading?:string }>()
defineEmits<{ select:[task:PipelineTask] }>()
</script>
<template><section class="pipeline" aria-labelledby="pipeline-title"><div class="heading"><div><p class="eyebrow">Điều phối</p><h2 id="pipeline-title">{{ heading || 'Luồng công việc' }}</h2></div><span>{{ tasks.length }} việc</span></div><ul v-if="tasks.length"><li v-for="task in tasks" :key="task.id"><button class="task focus" type="button" @click="$emit('select', task)"><span class="task-index" aria-hidden="true">◆</span><span class="task-copy"><strong>{{ task.title }}</strong><small v-if="task.owner || task.updatedAt">{{ task.owner || 'Chưa phân công' }}<template v-if="task.updatedAt"> · {{ task.updatedAt }}</template></small></span><TaskStateBadge :state="task.state" /></button></li></ul><p v-else class="empty">Chưa có công việc trong luồng này.</p></section></template>
