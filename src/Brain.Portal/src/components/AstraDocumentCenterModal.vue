<script setup lang="ts">
import { computed, ref } from 'vue'
import type { WikiDocument } from '../api/brainClient'
import { filterDocuments, type DocumentTab } from './documentCenter'

const props = defineProps<{ documents:WikiDocument[]; selected:WikiDocument|null; loading:boolean; error:string; projectName?:string }>()
const emit = defineEmits<{ close:[]; select:[id:string]; retry:[] }>()
const tab = ref<DocumentTab>('wiki')
const query = ref('')
const tabs:{id:DocumentTab;label:string}[] = [{id:'wiki',label:'Wiki'},{id:'brd',label:'BRD'},{id:'evidence',label:'Evidence'}]
const visible = computed(() => filterDocuments(props.documents, tab.value, query.value))
const count = (id:DocumentTab) => filterDocuments(props.documents, id, '').length
</script>

<template>
  <div class="modal-backdrop" @click.self="emit('close')" @keydown.esc="emit('close')">
    <section class="document-modal" role="dialog" aria-modal="true" aria-labelledby="document-center-title" tabindex="-1">
      <header><div><small>ASTRA KNOWLEDGE VAULT</small><h2 id="document-center-title">Tài liệu · {{ projectName || 'Project' }}</h2></div><button class="icon-button" type="button" aria-label="Đóng Tài liệu" @click="emit('close')">×</button></header>
      <nav aria-label="Loại tài liệu"><button v-for="item in tabs" :key="item.id" type="button" :data-tab="item.id" :class="{active:tab===item.id}" @click="tab=item.id">{{ item.label }} <b>{{ count(item.id) }}</b></button></nav>
      <div class="document-body">
        <aside>
          <label>Tìm trong {{ tab.toUpperCase() }}<input v-model="query" type="search" placeholder="Tên hoặc nguồn tài liệu" /></label>
          <p v-if="loading" class="state">Đang tải tài liệu…</p>
          <div v-else-if="error" class="state error">{{ error }}<button type="button" @click="emit('retry')">Thử lại</button></div>
          <p v-else-if="visible.length===0" class="state">Chưa có tài liệu {{ tab.toUpperCase() }} trong Project này.</p>
          <button v-for="document in visible" v-else :key="document.id" type="button" class="document-file" :class="{selected:selected?.id===document.id}" :data-document-id="document.id" @click="emit('select',document.id)"><span class="folder-icon">▱</span><span><strong>{{ document.title }}</strong><small>{{ document.source || 'Brain Wiki' }}</small></span></button>
        </aside>
        <main class="document-viewer">
          <div v-if="selected"><header><div><small>{{ tab.toUpperCase() }} DOCUMENT</small><h3>{{ selected.title }}</h3></div><span>READ ONLY</span></header><pre>{{ selected.content || 'Đang tải nội dung…' }}</pre></div>
          <div v-else class="viewer-empty"><span>◇</span><strong>Chọn một tài liệu để xem</strong><p>Nội dung được tải theo đúng Workspace và Project hiện tại.</p></div>
        </main>
      </div>
    </section>
  </div>
</template>

<style scoped>
.modal-backdrop{position:fixed;inset:0;z-index:1200;display:grid;place-items:center;padding:28px;background:rgba(1,7,20,.78);backdrop-filter:blur(9px)}.document-modal{width:min(1120px,96vw);height:min(760px,90vh);display:grid;grid-template-rows:auto auto 1fr;overflow:hidden;border:1px solid #22d3ee;border-radius:16px;background:#081327;color:#e8f2ff;box-shadow:0 26px 90px #000b}.document-modal>header{display:flex;justify-content:space-between;align-items:center;padding:20px 24px;border-bottom:1px solid #1e3359}.document-modal small{font:700 10px var(--font-mono);letter-spacing:.12em;color:#58e9ff}.document-modal h2,.document-modal h3{margin:5px 0 0}.icon-button{width:34px;height:34px;border:1px solid #29436d;border-radius:50%;background:#0d1a32;color:#fff;font-size:22px}.document-modal>nav{display:flex;gap:8px;padding:12px 24px;border-bottom:1px solid #1e3359}.document-modal>nav button{padding:8px 14px;border:1px solid #29436d;border-radius:8px;background:#0d1a32;color:#a9bad5}.document-modal>nav button.active{border-color:#22d3ee;background:#073149;color:#fff}.document-modal>nav b{margin-left:7px;color:#58e9ff}.document-body{min-height:0;display:grid;grid-template-columns:340px 1fr}.document-body aside{overflow:auto;padding:16px;border-right:1px solid #1e3359;background:#071022}.document-body label{display:grid;gap:7px;font:700 10px var(--font-mono);color:#8fa7c9}.document-body input{height:38px;padding:0 12px;border:1px solid #29436d;border-radius:8px;background:#050c1b;color:#fff}.document-file{width:100%;display:grid;grid-template-columns:32px 1fr;gap:9px;margin-top:8px;padding:11px;text-align:left;border:1px solid #1e3359;border-radius:9px;background:#0b1830;color:#e8f2ff}.document-file.selected{border-color:#22d3ee;background:#073149}.document-file strong,.document-file small{display:block;overflow:hidden;text-overflow:ellipsis}.document-file small{margin-top:4px;color:#7f9bc1}.folder-icon{font-size:25px;color:#22d3ee}.state{padding:28px 8px;text-align:center;color:#8298b8}.state.error{color:#fb7185}.state button{display:block;margin:10px auto}.document-viewer{min-width:0;overflow:auto;padding:22px;background:radial-gradient(circle at 100% 0,#0a2840 0,transparent 38%),#081327}.document-viewer>div>header{display:flex;justify-content:space-between;padding-bottom:15px;border-bottom:1px solid #1e3359}.document-viewer header span{font:700 9px var(--font-mono);color:#34d399}.document-viewer pre{white-space:pre-wrap;word-break:break-word;font:13px/1.7 var(--font-mono);color:#c8d8ef}.viewer-empty{height:100%;display:grid;place-content:center;text-align:center;color:#8097ba}.viewer-empty>span{font-size:44px;color:#22d3ee}.viewer-empty strong{margin-top:12px;color:#e8f2ff}@media(max-width:760px){.modal-backdrop{padding:8px}.document-body{grid-template-columns:1fr}.document-body aside{max-height:38vh;border-right:0;border-bottom:1px solid #1e3359}.document-modal{height:96vh}}
</style>
