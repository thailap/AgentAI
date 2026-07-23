<script setup lang="ts">
withDefaults(defineProps<{ name:string; role:string; status:'online'|'idle'|'offline'; detail?:string; lastSeen?:string }>(), { status: 'online' })
</script>
<template><article class="heartbeat"><div class="avatar" aria-hidden="true">{{ name.slice(0,1).toUpperCase() }}</div><div class="identity"><strong>{{ name }}</strong><small>{{ role }}</small><p v-if="detail">{{ detail }}</p></div><div class="pulse" :class="`pulse-${status}`"><span aria-hidden="true">●</span>{{ status==='online'?'Đang hoạt động':status==='idle'?'Đang chờ':'Ngoại tuyến' }}<small v-if="lastSeen">{{ lastSeen }}</small></div></article></template>
