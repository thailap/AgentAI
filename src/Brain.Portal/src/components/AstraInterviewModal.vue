<script setup lang="ts">
import { ref, watch } from 'vue'
import type { AstraInterviewSessionDto } from '../api/brainClient'

const props = defineProps<{ session:AstraInterviewSessionDto; submitting:boolean; error?:string }>()
const emit = defineEmits<{ answered:[answer:string] }>()
const selected = ref('')
watch(() => props.session.question.id, () => { selected.value = '' })
function submit():void { if(selected.value && !props.submitting) emit('answered', selected.value) }
</script>

<template>
  <div class="interview-backdrop">
    <section role="dialog" aria-modal="true" aria-labelledby="interview-title" aria-describedby="interview-reason" class="interview-dialog">
      <header><span>ASTRA INTERVIEW</span><b>01 / 01</b></header>
      <div class="interview-body">
        <div class="astra-mark">A</div>
        <p class="eyebrow">CẦN BẠN XÁC NHẬN</p>
        <h2 id="interview-title">{{ session.question.prompt }}</h2>
        <p id="interview-reason" class="reason">{{ session.question.reason }}</p>
        <form @submit.prevent="submit">
          <label v-for="option in session.question.options" :key="option.value" :class="{ selected: selected === option.value }">
            <input v-model="selected" type="radio" name="astra-interview-answer" :value="option.value">
            <span><strong>{{ option.label }}</strong><small>{{ option.description }}</small></span><i>✓</i>
          </label>
          <p v-if="error" role="alert" class="error">{{ error }}</p>
          <button type="submit" :disabled="!selected || submitting">{{ submitting ? 'Đang lưu…' : 'Xác nhận và tiếp tục' }}</button>
        </form>
      </div>
      <footer>Astra chỉ hỏi khi câu trả lời có thể thay đổi Upgrade Plan.</footer>
    </section>
  </div>
</template>

<style scoped>
.interview-backdrop{position:fixed;z-index:200;inset:0;display:grid;place-items:center;padding:24px;background:rgba(2,6,18,.76);backdrop-filter:blur(12px)}.interview-dialog{width:min(620px,100%);overflow:hidden;border:1px solid rgba(66,221,255,.45);border-radius:16px;background:linear-gradient(145deg,rgba(14,24,48,.98),rgba(8,12,28,.98));box-shadow:0 30px 100px #000,0 0 50px rgba(66,221,255,.13);color:var(--galaxy-text)}header,footer{display:flex;justify-content:space-between;padding:14px 20px;border-bottom:1px solid var(--galaxy-border);color:var(--galaxy-cyan);font:700 .64rem var(--font-mono);letter-spacing:.14em}header b{color:var(--galaxy-text-muted)}.interview-body{padding:28px}.astra-mark{display:grid;place-items:center;width:48px;height:48px;margin-bottom:18px;border:1px solid var(--galaxy-cyan);border-radius:14px;background:var(--alpha-cyan);color:var(--galaxy-cyan);font:800 1.15rem var(--font-mono);box-shadow:0 0 24px var(--alpha-cyan)}.eyebrow{margin:0 0 8px;color:var(--galaxy-violet);font:700 .6rem var(--font-mono);letter-spacing:.14em}.interview-body h2{margin:0;font-size:1.35rem;line-height:1.3}.reason{margin:10px 0 22px;color:var(--galaxy-text-muted);font-size:.78rem;line-height:1.55}form{display:grid;gap:10px}label{display:grid;grid-template-columns:auto 1fr auto;gap:12px;align-items:center;padding:13px 14px;border:1px solid var(--galaxy-border);border-radius:9px;background:rgba(3,9,23,.55);cursor:pointer}label:hover,label:focus-within,.selected{border-color:var(--galaxy-cyan);background:var(--alpha-cyan)}input{accent-color:var(--galaxy-cyan)}label span{display:grid;gap:3px}label strong{font-size:.78rem}label small{color:var(--galaxy-text-muted);font-size:.66rem}label i{visibility:hidden;color:var(--galaxy-success);font-style:normal}.selected i{visibility:visible}form button{margin-top:8px;padding:12px;border:1px solid var(--galaxy-cyan);border-radius:8px;background:linear-gradient(90deg,var(--galaxy-cyan),var(--galaxy-violet));color:#04101f;font-weight:800;cursor:pointer}form button:disabled{opacity:.35;cursor:not-allowed}.error{margin:0;color:var(--galaxy-danger);font-size:.7rem}footer{border-top:1px solid var(--galaxy-border);border-bottom:0;color:var(--galaxy-hint);font-weight:500;letter-spacing:.04em}@media(max-width:640px){.interview-body{padding:20px}.interview-body h2{font-size:1.1rem}}
</style>
