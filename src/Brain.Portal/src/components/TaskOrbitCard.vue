<script setup lang="ts">
defineProps<{ title:string; state:string; detail?:string; correlationId?:string }>()
defineEmits<{ retry:[] }>()
</script>
<template><article class="task-card"><div class="task-top"><span class="state" :class="state.toLowerCase()"><span aria-hidden="true">●</span>{{ state }}</span><button v-if="state.toLowerCase() === 'error'" class="retry galaxy-focus" type="button" @click="$emit('retry')">Retry request</button></div><h3>{{ title }}</h3><p v-if="detail">{{ detail }}</p><code v-if="correlationId" class="galaxy-mono">{{ correlationId }}</code></article></template>
