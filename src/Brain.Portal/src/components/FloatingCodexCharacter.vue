<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import CodexCharacter3D from './CodexCharacter3D.vue'
import { ASTRA_SKILL_ARMORS, type AstraSkillId } from './astraSkillArmor'
import { onAstraSkillActivated } from './astraSkillRuntime'
import { backgroundForStage } from './astraEvolution'
import { useAstraEvolution } from '../composables/useAstraEvolution'
import { clampCharacterPosition, FLOATING_CHARACTER_POSITION_KEY, type Point } from './floatingCharacterPosition'

const props = withDefaults(defineProps<{ thinking?: boolean }>(), { thinking: false })

const scope = import.meta.env.VITE_BRAIN_WORKSPACE_ID && import.meta.env.VITE_BRAIN_PROJECT_ID
  ? { workspaceId: import.meta.env.VITE_BRAIN_WORKSPACE_ID, projectId: import.meta.env.VITE_BRAIN_PROJECT_ID }
  : undefined
const evolution = useAstraEvolution(import.meta.env.VITE_BRAIN_API_BASE || '/brain-api', scope)
const position = ref<Point>({ x: 12, y: 64 })
const minimized = ref(false)
const activeSkill = ref<AstraSkillId>('core')
const selectedArmor = computed(() => ASTRA_SKILL_ARMORS[activeSkill.value])
const background = computed(() => backgroundForStage(evolution.profile.value.stage))
const dragging = ref(false)
let offsetX = 0
let offsetY = 0
let stopSkillRuntime: (() => void) | undefined

const widgetSize = computed(() => minimized.value ? { width: 204, height: 42 } : { width: 286, height: 390 })
const widgetStyle = computed(() => ({ left: `${position.value.x}px`, top: `${position.value.y}px` }))
function cornerPosition(): Point { return clampCharacterPosition({ x: window.innerWidth-widgetSize.value.width-12,y:window.innerHeight-widgetSize.value.height-12 },{width:window.innerWidth,height:window.innerHeight},widgetSize.value) }
function persist(): void { localStorage.setItem(FLOATING_CHARACTER_POSITION_KEY, JSON.stringify(position.value)) }
function resetPosition(): void { position.value=cornerPosition();persist() }
function restorePosition(): void { try { const saved=JSON.parse(localStorage.getItem(FLOATING_CHARACTER_POSITION_KEY)??'') as Point;if(Number.isFinite(saved.x)&&Number.isFinite(saved.y)){position.value=clampCharacterPosition(saved,{width:window.innerWidth,height:window.innerHeight},widgetSize.value);return} } catch { /* use safe corner */ } position.value=cornerPosition() }
function beginDrag(event:PointerEvent):void{dragging.value=true;offsetX=event.clientX-position.value.x;offsetY=event.clientY-position.value.y;event.currentTarget instanceof HTMLElement&&event.currentTarget.setPointerCapture?.(event.pointerId)}
function move(event:PointerEvent):void{if(!dragging.value)return;position.value=clampCharacterPosition({x:event.clientX-offsetX,y:event.clientY-offsetY},{width:window.innerWidth,height:window.innerHeight},widgetSize.value)}
function endDrag():void{if(dragging.value)persist();dragging.value=false}
function toggleMinimized():void{minimized.value=!minimized.value;position.value=clampCharacterPosition(position.value,{width:window.innerWidth,height:window.innerHeight},widgetSize.value);persist()}
function keepVisible():void{position.value=clampCharacterPosition(position.value,{width:window.innerWidth,height:window.innerHeight},widgetSize.value)}
onMounted(()=>{restorePosition();stopSkillRuntime=onAstraSkillActivated(skill=>{activeSkill.value=skill;void evolution.record(skill)});window.addEventListener('resize',keepVisible)})
onBeforeUnmount(()=>{window.removeEventListener('resize',keepVisible);stopSkillRuntime?.()})
</script>

<template>
  <aside class="astra-evolution-widget" :class="[{ minimized, dragging }, `bg-${background}`]" :style="widgetStyle" data-testid="codex-character-widget" aria-label="Astra Evolution">
    <header data-testid="character-drag-handle" @pointerdown="beginDrag" @pointermove="move" @pointerup="endDrag" @pointercancel="endDrag">
      <span class="presence"><i></i><strong>ASTRA · LV.{{ evolution.profile.value.level }}</strong><small>{{ selectedArmor.shortLabel }} · {{ evolution.profile.value.pet }}</small></span>
      <div><button type="button" aria-label="Đưa nhân vật về góc phải" @click.stop="resetPosition">⌖</button><button type="button" :aria-label="minimized?'Mở rộng nhân vật':'Thu nhỏ nhân vật'" @click.stop="toggleMinimized">{{ minimized?'□':'—' }}</button></div>
    </header>
    <template v-if="!minimized">
      <div class="evolution-meta">
        <span>{{ evolution.profile.value.stage }}</span><b>{{ evolution.profile.value.activeItem }}</b>
        <i><em :style="{width:`${evolution.profile.value.xpProgress}%`}"></em></i>
        <small>{{ evolution.profile.value.xp }} XP · {{ evolution.stale.value?'Dữ liệu gần nhất':'Đồng bộ Brain API' }}</small>
      </div>
      <CodexCharacter3D :active-skill="activeSkill" :level="evolution.profile.value.level" :stage="evolution.profile.value.stage" :pet="evolution.profile.value.pet" :thinking="props.thinking" />
      <p class="loadout-reason">Tự trang bị theo kỹ năng đang hoạt động</p>
    </template>
  </aside>
</template>

<style scoped>
.astra-evolution-widget{position:fixed;z-index:80;width:286px;height:390px;overflow:visible;filter:drop-shadow(0 20px 30px rgba(0,0,0,.42));transition:width .18s ease,height .18s ease;pointer-events:auto}.astra-evolution-widget::before{content:"";position:absolute;inset:34px 8px 12px;border-radius:48% 48% 20% 20%;opacity:.8;pointer-events:none}.bg-core::before{background:radial-gradient(circle at 50% 44%,rgba(55,215,255,.16),transparent 56%)}.bg-neural::before{background:repeating-linear-gradient(90deg,transparent 0 22px,rgba(55,215,255,.06) 23px),radial-gradient(circle,rgba(116,92,255,.2),transparent 64%)}.bg-quantum::before{background:conic-gradient(from 45deg,transparent,rgba(116,92,255,.2),transparent,rgba(55,215,255,.16),transparent);animation:stage-spin 16s linear infinite}.bg-cosmic::before{background:radial-gradient(circle at 25% 20%,white 0 1px,transparent 2px),radial-gradient(circle at 75% 30%,#8b7cff 0 1px,transparent 2px),radial-gradient(ellipse,rgba(116,92,255,.3),transparent 65%);background-size:55px 55px,75px 75px,100% 100%}.minimized{width:204px;height:42px}.dragging{transition:none;user-select:none}header{position:absolute;z-index:4;top:0;left:50%;display:flex;align-items:center;justify-content:space-between;width:204px;height:40px;padding:0 6px 0 10px;transform:translateX(-50%);border:1px solid var(--galaxy-border);border-radius:20px;background:rgba(7,15,31,.92);box-shadow:0 0 18px rgba(55,215,255,.15);backdrop-filter:blur(12px);cursor:move;touch-action:none}.presence{display:grid;grid-template-columns:auto auto;align-items:center;column-gap:6px;color:var(--galaxy-text);font-family:var(--font-mono)}.presence i{grid-row:1/3;width:7px;height:7px;border-radius:50%;background:var(--galaxy-success);box-shadow:0 0 8px var(--galaxy-success)}.presence strong{font-size:.54rem;letter-spacing:.08em}.presence small{color:var(--galaxy-cyan);font-size:.4rem;letter-spacing:.06em}header div{display:flex}button{display:grid;place-items:center;width:25px;height:25px;padding:0;border:0;border-radius:50%;background:transparent;color:var(--galaxy-text-muted);cursor:pointer}button:hover,button:focus-visible{background:var(--alpha-cyan);color:var(--galaxy-cyan);outline:1px solid var(--galaxy-cyan)}.evolution-meta{position:absolute;z-index:3;top:46px;left:50%;display:grid;width:190px;transform:translateX(-50%);text-align:center;font-family:var(--font-mono);pointer-events:none}.evolution-meta span{color:var(--galaxy-violet);font-size:.47rem;letter-spacing:.12em;text-transform:uppercase}.evolution-meta b{overflow:hidden;color:var(--galaxy-text);font-size:.5rem;text-overflow:ellipsis;white-space:nowrap}.evolution-meta i{height:3px;margin-top:4px;background:var(--galaxy-border)}.evolution-meta em{display:block;height:100%;background:linear-gradient(90deg,var(--galaxy-cyan),var(--galaxy-violet));box-shadow:0 0 8px var(--galaxy-cyan)}.evolution-meta small{margin-top:3px;color:var(--galaxy-hint);font-size:.38rem}.astra-evolution-widget :deep(.character-stage){position:absolute;inset:58px 0 22px;height:310px}.loadout-reason{position:absolute;bottom:0;width:100%;margin:0;color:var(--galaxy-hint);font:.4rem var(--font-mono);text-align:center;letter-spacing:.06em}@keyframes stage-spin{to{transform:rotate(360deg)}}@media(max-width:760px){.astra-evolution-widget{width:220px;height:310px}.astra-evolution-widget :deep(.character-stage){height:238px}.minimized{width:204px;height:42px}}@media(prefers-reduced-motion:reduce){.astra-evolution-widget,.bg-quantum::before{transition:none;animation:none}}
</style>
