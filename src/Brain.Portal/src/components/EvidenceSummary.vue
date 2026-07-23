<script setup lang="ts">
withDefaults(defineProps<{ ready:number; total:number; pending?:number; label?:string }>(), { pending: 0, label: '' })
</script>
<template><section class="evidence" aria-labelledby="evidence-title"><div><p class="eyebrow">Bằng chứng</p><h2 id="evidence-title">{{ label || 'Tóm tắt kiểm chứng' }}</h2></div><div class="counts"><strong>{{ ready }}</strong><span>/ {{ total }} sẵn sàng</span></div><div class="track" role="progressbar" :aria-valuenow="ready" :aria-valuemin="0" :aria-valuemax="total" :aria-label="`${ready} trên ${total} bằng chứng sẵn sàng`"><span :style="{ width: `${total ? Math.min(100, ready / total * 100) : 0}%` }"></span></div><small v-if="pending">{{ pending }} mục đang chờ xử lý</small></section></template>
