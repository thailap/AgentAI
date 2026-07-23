<script setup lang="ts">
defineProps<{ permission:string; submitting:boolean; error?:string }>()
const emit = defineEmits<{ approve:[]; cancel:[] }>()
</script>
<template>
  <div class="permission-backdrop" role="dialog" aria-modal="true" aria-labelledby="permission-title">
    <section class="permission-dialog">
      <header><span>ASTRA SECURITY GATE</span><b>USER APPROVAL REQUIRED</b></header>
      <div class="permission-body">
        <div class="permission-mark">!</div>
        <p class="eyebrow">AGY REQUESTED A PRIVILEGE</p>
        <h2 id="permission-title">Cho phép Astra chạy quyền {{ permission }}?</h2>
        <p class="reason">AGY bị dừng vì tác vụ cần quyền ngoài sandbox. Chỉ Approve khi bạn tin tưởng tác vụ và workspace hiện tại.</p>
        <div class="permission-actions"><button type="button" class="secondary" @click="emit('cancel')">Từ chối</button><button type="button" :disabled="submitting" @click="emit('approve')">{{ submitting ? 'Đang cấp quyền…' : 'Approve và chạy lại' }}</button></div>
        <p v-if="error" class="error">{{ error }}</p>
      </div>
      <footer>Quyền chỉ áp dụng cho task này, không tự cấp toàn hệ thống.</footer>
    </section>
  </div>
</template>
<style scoped>
.permission-backdrop{position:fixed;z-index:240;inset:0;display:grid;place-items:center;padding:24px;background:rgba(2,6,18,.8);backdrop-filter:blur(12px)}.permission-dialog{width:min(560px,100%);border:1px solid #f59e0b;border-radius:16px;background:linear-gradient(145deg,#151d35,#080c1c);box-shadow:0 30px 100px #000,0 0 45px rgba(245,158,11,.14);color:#e5eefc}.permission-dialog header,.permission-dialog footer{display:flex;justify-content:space-between;padding:14px 20px;border-bottom:1px solid #334155;color:#fbbf24;font:700 .65rem ui-monospace,monospace;letter-spacing:.12em}.permission-dialog header b{color:#fde68a}.permission-body{padding:28px}.permission-mark{display:grid;place-items:center;width:46px;height:46px;border:1px solid #f59e0b;border-radius:14px;color:#fbbf24;font-size:24px;font-weight:800}.eyebrow{margin:18px 0 8px;color:#fbbf24;font:700 .62rem ui-monospace,monospace;letter-spacing:.14em}.permission-body h2{margin:0;font-size:1.3rem}.reason{color:#a8b6cd;font-size:.82rem;line-height:1.55}.permission-actions{display:flex;justify-content:flex-end;gap:10px;margin-top:22px}.permission-actions button{padding:11px 16px;border:1px solid #f59e0b;border-radius:8px;background:linear-gradient(90deg,#f59e0b,#fbbf24);color:#211205;font-weight:800;cursor:pointer}.permission-actions .secondary{border-color:#475569;background:#111b32;color:#cbd5e1}.permission-actions button:disabled{opacity:.55}.error{color:#fca5a5;font-size:.75rem}.permission-dialog footer{border-top:1px solid #334155;border-bottom:0;color:#94a3b8;font-weight:500;letter-spacing:.03em}
</style>
