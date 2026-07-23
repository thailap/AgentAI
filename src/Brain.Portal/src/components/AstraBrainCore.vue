<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import BrainLines3D from './BrainLines3D.vue'
const props = withDefaults(defineProps<{ thinking?: boolean }>(), { thinking: false })

const rotateX = ref(0)
const rotateY = ref(0)
const zoom = ref(1)
const dragging = ref(false)
const pulsing = ref(false)
let lastX = 0
let lastY = 0
let pulseTimer: ReturnType<typeof setTimeout> | undefined

const coreStyle = computed(() => ({
  '--brain-rotate-x': `${rotateX.value}deg`,
  '--brain-rotate-y': `${rotateY.value}deg`,
  '--brain-zoom': String(zoom.value),
}))

function beginDrag(event: PointerEvent): void {
  dragging.value = true
  lastX = event.clientX
  lastY = event.clientY
  event.currentTarget instanceof HTMLElement && event.currentTarget.setPointerCapture?.(event.pointerId)
}

function drag(event: PointerEvent): void {
  if (!dragging.value) return
  rotateY.value = Math.max(-22, Math.min(22, rotateY.value + (event.clientX - lastX) * .16))
  rotateX.value = Math.max(-14, Math.min(14, rotateX.value - (event.clientY - lastY) * .12))
  lastX = event.clientX
  lastY = event.clientY
}

function endDrag(): void { dragging.value = false }
function adjustZoom(event: WheelEvent): void {
  zoom.value = Math.max(.82, Math.min(1.28, Number((zoom.value + (event.deltaY < 0 ? .08 : -.08)).toFixed(2))))
}
function resetView(): void { rotateX.value = 0; rotateY.value = 0; zoom.value = 1 }
function controlWithKeyboard(event: KeyboardEvent): void {
  if (event.key === 'ArrowLeft') rotateY.value = Math.max(-22, rotateY.value - 4)
  else if (event.key === 'ArrowRight') rotateY.value = Math.min(22, rotateY.value + 4)
  else if (event.key === 'ArrowUp') rotateX.value = Math.max(-14, rotateX.value - 4)
  else if (event.key === 'ArrowDown') rotateX.value = Math.min(14, rotateX.value + 4)
  else if (event.key === '+' || event.key === '=') zoom.value = Math.min(1.28, Number((zoom.value + .08).toFixed(2)))
  else if (event.key === '-') zoom.value = Math.max(.82, Number((zoom.value - .08).toFixed(2)))
  else if (event.key === 'Home' || event.key === 'Escape') resetView()
  else if (event.key === 'Enter' || event.key === ' ') activatePulse()
  else return
  event.preventDefault()
}
function activatePulse(): void {
  pulsing.value = false
  clearTimeout(pulseTimer)
  requestAnimationFrame(() => {
    pulsing.value = true
    pulseTimer = setTimeout(() => { pulsing.value = false }, 900)
  })
}
onBeforeUnmount(() => clearTimeout(pulseTimer))
</script>

<template>
  <div
    class="astra-brain-core"
    :class="{ dragging, pulsing, thinking: props.thinking }"
    :style="coreStyle"
    role="img"
    aria-label="Astra Brain Core với hai bán cầu thần kinh đang hoạt động"
    tabindex="0"
    data-testid="interactive-brain-core"
    @pointerdown="beginDrag"
    @pointermove="drag"
    @pointerup="endDrag"
    @pointercancel="endDrag"
    @wheel.prevent="adjustZoom"
    @keydown="controlWithKeyboard"
    @dblclick="resetView"
    @click="activatePulse"
  >
    <BrainLines3D class="telemetry-field" />
    <div class="orbit orbit-wide" aria-hidden="true"></div>
    <div class="orbit orbit-tilted" aria-hidden="true"></div>
    <div class="brain-model" aria-hidden="true">
      <div class="brain-glow"></div>
      <img
        class="brain-anatomy"
        data-testid="anatomical-brain"
        src="/assets/brain-remove-bg.png"
        alt=""
        draggable="false"
      >
    </div>
    <div class="core-caption" aria-hidden="true">
      <strong>ASTRA</strong>
      <span>NEURAL CORE · ONLINE</span>
    </div>
    <div class="interaction-hint" aria-hidden="true">KÉO XOAY · LĂN ZOOM · DOUBLE-CLICK RESET</div>
  </div>
</template>

<style scoped>
.astra-brain-core {
  position: absolute;
  inset: 0;
  overflow: hidden;
  isolation: isolate;
  cursor: grab;
  outline: none;
  touch-action: none;
}

.astra-brain-core:focus-visible {
  box-shadow: inset 0 0 0 1px var(--galaxy-cyan), inset 0 0 24px rgba(68, 220, 255, .12);
}

.astra-brain-core.dragging { cursor: grabbing; }

.brain-model {
  position: absolute;
  inset: 0;
  z-index: 3;
  transform: perspective(900px) rotateX(var(--brain-rotate-x)) rotateY(var(--brain-rotate-y)) scale(var(--brain-zoom));
  transform-style: preserve-3d;
  transition: transform 160ms ease-out;
  pointer-events: none;
}

.telemetry-field {
  position: absolute;
  inset: 0;
  opacity: .58;
  z-index: 1;
}

.brain-anatomy {
  position: absolute;
  z-index: 1;
  left: 50%;
  top: 48%;
  width: min(70%, 760px);
  height: 94%;
  object-fit: contain;
  transform: translate(-50%, -50%);
  filter: saturate(1.14) contrast(1.08) drop-shadow(0 0 20px rgba(38, 201, 255, .32)) drop-shadow(0 0 42px rgba(142, 88, 255, .22));
  animation: neural-breathe 5s ease-in-out infinite;
  user-select: none;
}

.brain-glow {
  position: absolute;
  z-index: 0;
  left: 50%;
  top: 48%;
  width: 46%;
  aspect-ratio: 1.35;
  border-radius: 50%;
  background: radial-gradient(ellipse, rgba(48, 161, 255, .2), rgba(106, 68, 255, .09) 48%, transparent 72%);
  transform: translate(-50%, -50%);
  filter: blur(18px);
}

.orbit {
  position: absolute;
  z-index: 2;
  left: 50%;
  top: 48%;
  width: min(61%, 660px);
  aspect-ratio: 2.25;
  border: 1px solid rgba(76, 219, 255, .33);
  border-radius: 50%;
  box-shadow: 0 0 22px rgba(34, 207, 255, .1), inset 0 0 18px rgba(98, 69, 255, .08);
  transform: translate(-50%, -50%) rotate(-7deg);
  animation: orbit-drift 12s ease-in-out infinite alternate;
}

.orbit::before,
.orbit::after {
  content: '';
  position: absolute;
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: #58e9ff;
  box-shadow: 0 0 10px #58e9ff;
}

.orbit::before { left: 9%; top: 23%; }
.orbit::after { right: 8%; bottom: 20%; background: #a572ff; box-shadow: 0 0 10px #a572ff; }
.orbit-tilted { width: min(36%, 390px); aspect-ratio: 1.2; border-color: rgba(153, 103, 255, .27); transform: translate(-50%, -50%) rotate(68deg); }

.core-caption {
  position: absolute;
  z-index: 4;
  left: 50%;
  bottom: 8px;
  display: grid;
  justify-items: center;
  gap: 3px;
  transform: translateX(-50%);
  color: #dffbff;
  font-family: var(--font-mono);
  letter-spacing: .14em;
  text-shadow: 0 0 12px rgba(61, 222, 255, .7);
}

.core-caption strong { font-size: .72rem; }
.core-caption span { color: var(--galaxy-cyan); font-size: .46rem; }

.interaction-hint {
  position: absolute;
  z-index: 5;
  right: 12px;
  bottom: 9px;
  padding: 4px 7px;
  border: 1px solid rgba(68, 220, 255, .18);
  border-radius: 3px;
  background: rgba(4, 11, 24, .68);
  color: var(--galaxy-hint);
  font: .44rem var(--font-mono);
  letter-spacing: .08em;
  opacity: .72;
  transition: opacity 160ms ease, color 160ms ease;
}

.astra-brain-core:hover .interaction-hint,
.astra-brain-core:focus-visible .interaction-hint { color: var(--galaxy-cyan); opacity: 1; }
.astra-brain-core.pulsing .brain-model { animation: neural-pulse 900ms ease-out; }
.astra-brain-core.pulsing .orbit { border-color: rgba(102, 238, 255, .82); box-shadow: 0 0 34px rgba(55, 219, 255, .42); }
.astra-brain-core.thinking .brain-model { animation: neural-thinking 1.8s ease-in-out infinite; }
.astra-brain-core.thinking .brain-glow { animation: thinking-glow 1.4s ease-in-out infinite; }
.astra-brain-core.thinking .orbit { animation-duration: 3.5s; border-color: rgba(102, 238, 255, .72); box-shadow: 0 0 30px rgba(55, 219, 255, .28); }
.astra-brain-core.thinking .core-caption span { color: #fbbf24; }

@keyframes neural-breathe {
  0%, 100% { transform: translate(-50%, -50%) scale(1); filter: saturate(1.1) contrast(1.08) drop-shadow(0 0 18px rgba(38, 201, 255, .3)) drop-shadow(0 0 38px rgba(142, 88, 255, .2)); }
  50% { transform: translate(-50%, -50%) scale(1.018); filter: saturate(1.25) contrast(1.1) drop-shadow(0 0 25px rgba(38, 201, 255, .42)) drop-shadow(0 0 48px rgba(142, 88, 255, .3)); }
}

@keyframes orbit-drift {
  to { transform: translate(-50%, -50%) rotate(4deg) scale(1.02); }
}

@keyframes neural-pulse {
  0% { filter: brightness(1); }
  36% { filter: brightness(1.65) saturate(1.35); }
  100% { filter: brightness(1); }
}
@keyframes neural-thinking { 0%,100% { transform: perspective(900px) rotateX(var(--brain-rotate-x)) rotateY(var(--brain-rotate-y)) scale(var(--brain-zoom)); filter: brightness(1); } 50% { transform: perspective(900px) rotateX(var(--brain-rotate-x)) rotateY(var(--brain-rotate-y)) scale(calc(var(--brain-zoom) * 1.035)); filter: brightness(1.3) saturate(1.25); } }
@keyframes thinking-glow { 0%,100% { opacity: .7; transform: translate(-50%,-50%) scale(.94); } 50% { opacity: 1; transform: translate(-50%,-50%) scale(1.12); } }

@media (max-width: 760px) {
  .brain-anatomy { width: 92%; height: 84%; top: 45%; }
  .orbit-wide { width: 82%; }
  .orbit-tilted { width: 54%; }
  .core-caption { bottom: 4px; }
  .interaction-hint { display: none; }
}

@media (prefers-reduced-motion: reduce) {
  .brain-anatomy,
  .orbit,
  .brain-model { animation: none; }
}
</style>
