<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'

type VoiceState = 'idle' | 'listening' | 'processing' | 'speaking' | 'error'
const props = withDefaults(defineProps<{ demoMode?: boolean; compact?: boolean }>(), { demoMode: false, compact: false })
const emit = defineEmits<{ start: []; stop: [duration: number]; volume: [value: number]; transcript: [text: string]; status: [value: string] }>()

const state = ref<VoiceState>('idle')
const durationMs = ref(0)
const level = ref(0)
const bars = ref(Array.from({ length: 24 }, () => 8))
let stream: MediaStream | undefined
let context: AudioContext | undefined
let analyser: AnalyserNode | undefined
let animation = 0
let startedAt = 0
let demoTimer: number | undefined
type SpeechRecognitionLike = { lang: string; interimResults: boolean; continuous: boolean; start(): void; stop(): void; onresult?: (event: { results: ArrayLike<{ 0: { transcript: string }; isFinal: boolean }> }) => void; onerror?: () => void; onend?: () => void }
type SpeechRecognitionConstructor = new () => SpeechRecognitionLike
let recognition: SpeechRecognitionLike | undefined

const label = computed(() => ({ idle: 'Chạm để nói', listening: 'Đang nghe bạn…', processing: 'Đang xử lý…', speaking: 'Astra đang trả lời…', error: 'Không thể truy cập microphone' })[state.value])
const elapsed = computed(() => {
  const total = Math.floor(durationMs.value / 1000)
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`
})

function stopMedia(): void {
  cancelAnimationFrame(animation)
  stream?.getTracks().forEach(track => track.stop())
  void context?.close()
  stream = undefined; context = undefined; analyser = undefined
}

function recognitionConstructor(): SpeechRecognitionConstructor | undefined {
  return (window as typeof window & { SpeechRecognition?: SpeechRecognitionConstructor; webkitSpeechRecognition?: SpeechRecognitionConstructor }).SpeechRecognition
    ?? (window as typeof window & { webkitSpeechRecognition?: SpeechRecognitionConstructor }).webkitSpeechRecognition
}

function animate(): void {
  if (state.value !== 'listening') return
  durationMs.value = performance.now() - startedAt
  if (analyser) {
    const data = new Uint8Array(analyser.frequencyBinCount)
    analyser.getByteFrequencyData(data)
    const average = data.reduce((sum, value) => sum + value, 0) / Math.max(data.length, 1)
    level.value = Math.min(100, average / 1.6)
    bars.value = bars.value.map((_, index) => Math.max(8, (data[index % data.length] / 255) * 58))
  } else {
    level.value = 28 + Math.random() * 58
    bars.value = bars.value.map(() => 10 + Math.random() * 48)
  }
  emit('volume', level.value)
  animation = requestAnimationFrame(animate)
}

async function start(): Promise<void> {
  state.value = 'listening'; durationMs.value = 0; startedAt = performance.now(); emit('start')
  if (!props.demoMode) {
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true })
      emit('status', 'Mic đang hoạt động')
      context = new AudioContext()
      analyser = context.createAnalyser(); analyser.fftSize = 64
      context.createMediaStreamSource(stream).connect(analyser)
      const Recognition = recognitionConstructor()
      if (!Recognition) { emit('status', 'Mic OK · chưa có nhận dạng giọng nói'); animate(); return }
      recognition = new Recognition(); recognition.lang = 'vi-VN'; recognition.interimResults = false; recognition.continuous = false
      recognition.onresult = event => {
        const text = Array.from(event.results).filter(result => result.isFinal).map(result => result[0].transcript).join(' ').trim()
        if (!text) return
        recognition = undefined; stopMedia(); state.value = 'processing'; emit('transcript', text)
      }
      recognition.onerror = () => { recognition = undefined; state.value = 'error'; emit('status', 'Lỗi nhận dạng giọng nói'); stopMedia() }
      recognition.start()
    } catch {
      state.value = 'error'; emit('status', 'Microphone bị chặn hoặc không khả dụng'); stopMedia(); return
    }
  }
  animate()
}

function stop(): void {
  const seconds = Math.max(1, Math.round(durationMs.value / 1000))
  recognition?.stop(); recognition = undefined; stopMedia(); emit('stop', seconds); state.value = 'processing'
  demoTimer = window.setTimeout(() => {
    state.value = 'speaking'
    demoTimer = window.setTimeout(() => { state.value = 'idle'; durationMs.value = 0; level.value = 0 }, 1800)
  }, 800)
}

function toggle(): void {
  if (state.value === 'listening') stop()
  else if (state.value === 'idle' || state.value === 'error') void start()
}

onBeforeUnmount(() => { recognition?.stop(); recognition = undefined; stopMedia(); if (demoTimer) clearTimeout(demoTimer) })
</script>

<template>
  <div class="voice-orb" :class="[`is-${state}`, { compact: props.compact }]">
    <button class="orb-button" type="button" :aria-pressed="state === 'listening'" :aria-label="label" @click="toggle">
      <span class="pulse pulse-one" aria-hidden="true"></span><span class="pulse pulse-two" aria-hidden="true"></span>
      <svg v-if="state === 'listening' || state === 'idle' || state === 'error'" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 15a3 3 0 0 0 3-3V6a3 3 0 1 0-6 0v6a3 3 0 0 0 3 3Z"/><path d="M19 11v1a7 7 0 0 1-14 0v-1M12 19v3M8 22h8"/></svg>
      <span v-else-if="state === 'processing'" class="spinner" aria-hidden="true"></span>
      <svg v-else viewBox="0 0 24 24" aria-hidden="true"><path d="M11 5 6 9H2v6h4l5 4V5Zm4 4a4 4 0 0 1 0 6m2-8a7 7 0 0 1 0 10"/></svg>
    </button>
    <div class="waveform" aria-hidden="true"><i v-for="(height,index) in bars" :key="index" :style="{ height: `${height}%` }"></i></div>
    <div class="voice-copy" role="status" aria-live="polite"><strong>{{ label }}</strong><span>{{ elapsed }} · {{ Math.round(level) }}%</span></div>
  </div>
</template>

<style scoped>
.voice-orb{display:grid;grid-template-columns:auto minmax(100px,1fr) auto;align-items:center;gap:14px;min-width:0}.orb-button{position:relative;display:grid;place-items:center;width:54px;height:54px;border:1px solid var(--galaxy-border);border-radius:50%;background:radial-gradient(circle at 38% 30%,var(--alpha-cyan),var(--core-ink));color:var(--galaxy-text-muted);cursor:pointer;box-shadow:inset 0 0 18px var(--alpha-violet)}.orb-button svg{width:23px;height:23px;fill:none;stroke:currentColor;stroke-width:1.7;stroke-linecap:round;stroke-linejoin:round}.is-listening .orb-button{color:var(--galaxy-cyan);border-color:var(--galaxy-cyan);box-shadow:0 0 24px var(--core-glow),inset 0 0 18px var(--alpha-cyan)}.is-processing .orb-button{color:var(--galaxy-warning);border-color:var(--galaxy-warning)}.is-speaking .orb-button{color:var(--galaxy-success);border-color:var(--galaxy-success)}.is-error .orb-button{color:var(--galaxy-danger);border-color:var(--galaxy-danger)}.pulse{position:absolute;inset:-1px;border:1px solid currentColor;border-radius:50%;opacity:0}.is-listening .pulse{animation:voice-pulse 1.6s infinite}.is-listening .pulse-two{animation-delay:.55s}.waveform{display:flex;align-items:center;justify-content:center;gap:3px;height:44px;min-width:0}.waveform i{width:3px;min-height:4px;border-radius:4px;background:var(--galaxy-border);transition:height .08s}.is-listening .waveform i{background:var(--galaxy-cyan)}.is-processing .waveform i{background:var(--galaxy-warning)}.is-speaking .waveform i{background:var(--galaxy-success);animation:speak-wave .75s ease-in-out infinite alternate}.voice-copy{display:grid;gap:3px;min-width:118px;text-align:right}.voice-copy strong{font-size:.72rem}.voice-copy span{color:var(--galaxy-text-muted);font:.62rem var(--font-mono)}.spinner{width:22px;height:22px;border:2px solid var(--galaxy-border);border-top-color:currentColor;border-radius:50%;animation:spin .8s linear infinite}.compact .waveform{display:none}.compact{grid-template-columns:auto auto}.compact .voice-copy{min-width:100px}@keyframes voice-pulse{to{transform:scale(1.7);opacity:0}}@keyframes speak-wave{to{height:75%}}@keyframes spin{to{transform:rotate(360deg)}}@media(max-width:700px){.voice-orb{grid-template-columns:auto 1fr}.waveform{display:none}.voice-copy{text-align:left}}@media(prefers-reduced-motion:reduce){.pulse,.waveform i,.spinner{animation:none!important}}
</style>
