<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import * as Zdog from 'zdog'
import { ASTRA_SKILL_ARMORS, calculatePointerLook, type AstraArmorModule, type AstraSkillId } from './astraSkillArmor'

const props = withDefaults(defineProps<{ activeSkill?: AstraSkillId; level?: number; stage?: string; pet?: string; thinking?: boolean }>(), { activeSkill: 'core', level: 1, stage: 'Core Chamber', pet: 'Nova', thinking: false })

const canvas = ref<HTMLCanvasElement | null>(null)
let frame = 0
let observer: ResizeObserver | undefined
let removePointerListener: (() => void) | undefined

const palette = {
  dark: '#080000', light: '#fff', skin: 'hsl(120, 40%, 80%)',
  skinHighlight: 'hsl(120, 40%, 90%)', skinShadow: 'hsl(120, 30%, 60%)',
  flesh: 'hsl(120, 50%, 30%)', tears: 'hsla(195, 75%, 60%, .72)',
}

function addEye(parent: Zdog.Anchor, x: number) {
  const anchor = new Zdog.Anchor({ addTo: parent, translate: { x, y: -28, z: 99 }, rotate: { y: x < 0 ? Zdog.TAU / 18 : -Zdog.TAU / 18 } })
  new Zdog.Ellipse({ addTo: anchor, width: 68, height: 78, stroke: 3, fill: true, color: palette.skinShadow, translate: { z: -3 } })
  const eye = new Zdog.Ellipse({ addTo: anchor, width: 54, height: 66, stroke: 2, fill: true, color: palette.dark, translate: { y: 4, z: 1 } })
  new Zdog.Shape({ addTo: eye, stroke: 14, color: palette.light, translate: { x: -9, y: -10, z: 4 } })
  new Zdog.Shape({
    addTo: anchor, fill: true, stroke: 0, color: palette.tears, translate: { y: 36, z: 5 },
    path: [{ x: -15, y: 0 }, { x: 15, y: 0 }, { x: 11, y: 70, z: -32 }, { arc: [{ x: 0, y: 83, z: -35 }, { x: -11, y: 70, z: -32 }] }],
  })
  return eye
}

onMounted(() => {
  if (!canvas.value) return
  const root = canvas.value.parentElement!
  const illo = new Zdog.Illustration({ element: canvas.value, dragRotate: true })
  const head = new Zdog.Anchor({ addTo: illo, translate: { y: -46 } })
  new Zdog.Shape({ addTo: head, stroke: 224, color: palette.skinShadow, path: [{ x: -5 }, { x: 5 }] })
  new Zdog.Shape({ addTo: head, stroke: 211, color: palette.skin, translate: { x: -5, z: 3 } })
  const rightEye = addEye(head, -65)
  const leftEye = addEye(head, 65)

  const mouth = new Zdog.Anchor({ addTo: head, translate: { y: 40, z: 103 }, rotate: { x: -Zdog.TAU / 45 } })
  new Zdog.Ellipse({ addTo: mouth, width: 65, height: 43, stroke: 8, fill: true, color: palette.flesh, backface: palette.flesh })
  new Zdog.Shape({ addTo: mouth, stroke: 8, color: palette.light, translate: { y: -8, z: 4 }, path: [{ x: -22 }, { x: 22 }] })
  new Zdog.Shape({ addTo: mouth, stroke: 7, color: palette.skinHighlight, translate: { y: -26, z: 2 }, path: [{ x: -34 }, { bezier: [{ x: -15, y: -8 }, { x: 15, y: -8 }, { x: 34 }] }] })

  const body = new Zdog.Anchor({ addTo: illo, translate: { y: 83 } })
  const torso = new Zdog.Shape({ addTo: body, stroke: 66, color: palette.skinShadow, path: [{ y: -15 }, { y: 45 }] })
  new Zdog.Shape({ addTo: body, stroke: 58, color: palette.skin, translate: { x: -3, z: 4 }, path: [{ y: -15 }, { y: 45 }] })
  const leftArm = new Zdog.Shape({ addTo: body, stroke: 29, color: palette.skin, path: [{ x: -28, y: -10 }, { bezier: [{ x: -48, y: 3 }, { x: -55, y: 25 }, { x: -51, y: 51 }] }] })
  leftArm.copy({ path: [{ x: 28, y: -10 }, { bezier: [{ x: 48, y: 3 }, { x: 55, y: 25 }, { x: 51, y: 51 }] }] })
  const legs = new Zdog.Anchor({ addTo: body, translate: { y: 57 } })
  const leg = new Zdog.Shape({ addTo: legs, stroke: 27, color: palette.skin, path: [{ x: -20 }, { x: -23, y: 52 }] })
  leg.copy({ path: [{ x: 20 }, { x: 23, y: 52 }] })
  new Zdog.Hemisphere({ addTo: legs, diameter: 24, stroke: 5, color: palette.skin, backface: palette.skinShadow, translate: { x: -24, y: 59, z: 6 }, rotate: { x: Zdog.TAU / 4 } })
  new Zdog.Hemisphere({ addTo: legs, diameter: 24, stroke: 5, color: palette.skin, backface: palette.skinShadow, translate: { x: 24, y: 59, z: 6 }, rotate: { x: Zdog.TAU / 4 } })

  const armorGroups = {} as Record<AstraArmorModule, Zdog.Group>
  const armorShapes: Zdog.Shape[] = []
  const group = (module: AstraArmorModule, addTo: Zdog.Anchor = illo) => armorGroups[module] = new Zdog.Group({ addTo, visible: false })
  const armorShape = <T extends Zdog.Shape>(shape: T): T => { armorShapes.push(shape); return shape }
  const halo = group('halo')
  armorShape(new Zdog.Ellipse({ addTo: halo, diameter: 305, stroke: 4, color: palette.tears, translate: { y: -42, z: -112 } }))
  const headset = group('headset', head)
  armorShape(new Zdog.Ellipse({ addTo: headset, width: 246, height: 218, stroke: 10, color: palette.tears, translate: { z: -4 } }))
  armorShape(new Zdog.Shape({ addTo: headset, stroke: 28, color: palette.tears, translate: { x: -114, y: -5, z: 20 } }))
  armorShape(new Zdog.Shape({ addTo: headset, stroke: 28, color: palette.tears, translate: { x: 114, y: -5, z: 20 } }))
  const visor = group('visor', head)
  armorShape(new Zdog.RoundedRect({ addTo: visor, width: 166, height: 58, cornerRadius: 22, stroke: 7, fill: false, color: palette.tears, translate: { y: -25, z: 118 } }))
  const shoulders = group('shoulders', body)
  armorShape(new Zdog.Hemisphere({ addTo: shoulders, diameter: 58, stroke: 5, color: palette.tears, backface: palette.skinShadow, translate: { x: -49, y: -8, z: 15 }, rotate: { x: Zdog.TAU / 4 } }))
  armorShape(new Zdog.Hemisphere({ addTo: shoulders, diameter: 58, stroke: 5, color: palette.tears, backface: palette.skinShadow, translate: { x: 49, y: -8, z: 15 }, rotate: { x: Zdog.TAU / 4 } }))
  const tool = group('tool', body)
  armorShape(new Zdog.RoundedRect({ addTo: tool, width: 24, height: 72, cornerRadius: 7, stroke: 6, fill: true, color: palette.tears, translate: { x: 68, y: 25, z: 30 }, rotate: { z: -.2 } }))
  const drone = group('drone')
  armorShape(new Zdog.Shape({ addTo: drone, stroke: 24, color: palette.tears, translate: { x: 135, y: -130, z: 16 } }))
  armorShape(new Zdog.Ellipse({ addTo: drone, diameter: 43, stroke: 4, color: palette.tears, translate: { x: 135, y: -130, z: 16 }, rotate: { x: Zdog.TAU / 4 } }))
  const spectrum = group('spectrum')
  armorShape(new Zdog.Ellipse({ addTo: spectrum, width: 330, height: 235, stroke: 5, color: palette.tears, translate: { y: -36, z: -115 }, rotate: { z: .18 } }))
  const hologram = group('hologram', body)
  armorShape(new Zdog.RoundedRect({ addTo: hologram, width: 62, height: 78, cornerRadius: 8, stroke: 4, fill: false, color: palette.tears, translate: { x: -92, y: 12, z: 58 }, rotate: { y: -.18 } }))
  const shield = group('shield', body)
  armorShape(new Zdog.RoundedRect({ addTo: shield, width: 72, height: 96, cornerRadius: 25, stroke: 8, fill: false, color: palette.tears, translate: { x: 88, y: 22, z: 55 }, rotate: { y: .2 } }))
  const petOrbit = new Zdog.Anchor({ addTo: illo })
  const petGroups: Record<string, Zdog.Group> = {}
  const pet = (name: string) => petGroups[name] = new Zdog.Group({ addTo: petOrbit, visible: false, translate: { x: 142, y: -92, z: 24 } })
  const nova = pet('Nova')
  new Zdog.Shape({ addTo: nova, stroke: 28, color: '#65e6ff' })
  new Zdog.Ellipse({ addTo: nova, diameter: 42, stroke: 4, color: '#65e6ff', rotate: { x: Zdog.TAU / 4 } })
  const byte = pet('Byte')
  new Zdog.Box({ addTo: byte, width: 34, height: 28, depth: 24, stroke: 3, color: '#65e6ff', frontFace: '#07152b', rearFace: '#342a70', leftFace: '#342a70', rightFace: '#65e6ff', topFace: '#65e6ff', bottomFace: '#07152b' })
  new Zdog.Shape({ addTo: byte, stroke: 5, color: '#fff', translate: { x: -8, y: -2, z: 15 } })
  new Zdog.Shape({ addTo: byte, stroke: 5, color: '#fff', translate: { x: 8, y: -2, z: 15 } })
  const scout = pet('Scout')
  new Zdog.Hemisphere({ addTo: scout, diameter: 38, stroke: 5, color: '#ffc85b', backface: '#5e4513', rotate: { x: -Zdog.TAU / 4 } })
  new Zdog.Shape({ addTo: scout, stroke: 9, color: '#65e6ff', translate: { z: 15 } })
  const sentry = pet('Sentry')
  new Zdog.RoundedRect({ addTo: sentry, width: 38, height: 48, cornerRadius: 12, stroke: 6, fill: false, color: '#a88cff' })
  new Zdog.Shape({ addTo: sentry, stroke: 10, color: '#ff5ca8', translate: { z: 4 } })
  const pulse = pet('Pulse')
  new Zdog.Ellipse({ addTo: pulse, diameter: 34, stroke: 8, color: '#58f0ae' })
  new Zdog.Shape({ addTo: pulse, stroke: 5, color: '#fff', path: [{ x: -12 }, { x: -5, y: -10 }, { x: 3, y: 10 }, { x: 12 }] })
  const prism = pet('Prism')
  new Zdog.Polygon({ addTo: prism, radius: 23, sides: 3, stroke: 6, fill: true, color: '#a88cff', rotate: { z: -.5 } })
  const applyArmor = (skill: AstraSkillId) => {
    const armor = ASTRA_SKILL_ARMORS[skill]
    const accent = getComputedStyle(document.documentElement).getPropertyValue(armor.accentToken).trim() || palette.tears
    for (const [module, armorGroup] of Object.entries(armorGroups)) armorGroup.visible = armor.modules.includes(module as AstraArmorModule)
    for (const shape of armorShapes) shape.color = accent
  }
  const stopSkillWatch = watch(() => props.activeSkill, applyArmor, { immediate: true })
  const applyPet = (name: string) => { for (const [petName, petGroup] of Object.entries(petGroups)) petGroup.visible = petName === name }
  const stopPetWatch = watch(() => props.pet, applyPet, { immediate: true })

  observer = new ResizeObserver(() => {
    const width = Math.max(root.clientWidth, 1)
    const height = Math.max(root.clientHeight, 1)
    illo.setSize(width, height)
    illo.zoom = Math.min(width, height) / 390
  })
  observer.observe(root)

  const followPointer = (event: PointerEvent) => {
    if (!canvas.value) return
    const rect = canvas.value.getBoundingClientRect()
    const target = calculatePointerLook(event.clientX, event.clientY, rect)
    head.rotate.y += (target.y - head.rotate.y) * .18
    head.rotate.x += (target.x - head.rotate.x) * .18
  }
  window.addEventListener('pointermove', followPointer)
  removePointerListener = () => window.removeEventListener('pointermove', followPointer)

  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)').matches
  const animate = (time: number) => {
    if (!reduced) {
      const breath = 1 + Math.sin(time * (props.thinking ? .008 : .003)) * (props.thinking ? .055 : .025)
      torso.scale.set({ x: 1 / breath, y: breath, z: 1 })
      const blinkCycle = time % 4300
      const eyeScale = blinkCycle > 4150 ? Math.max(.08, Math.abs(blinkCycle - 4225) / 75) : 1
      rightEye.scale.y = eyeScale
      leftEye.scale.y = eyeScale
      drone.rotate.y = time * .0012
      spectrum.rotate.z = Math.sin(time * .001) * .12
      petOrbit.rotate.y = time * (props.thinking ? .0022 : .0007)
      petOrbit.translate.y = Math.sin(time * (props.thinking ? .005 : .002)) * (props.thinking ? 12 : 7)
    }
    illo.updateRenderGraph()
    frame = requestAnimationFrame(animate)
  }
  frame = requestAnimationFrame(animate)
  removePointerListener = () => {
    window.removeEventListener('pointermove', followPointer)
    stopSkillWatch()
    stopPetWatch()
  }
})

onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  observer?.disconnect()
  removePointerListener?.()
})
</script>

<template>
  <div class="character-stage" :data-skill="activeSkill" :data-stage="stage" :data-thinking="thinking" :aria-label="`Astra Level ${level} với Pet ${pet}, kéo để xoay`" role="img">
    <canvas ref="canvas" class="character-canvas"></canvas>
    <span>KÉO ASTRA ĐỂ XOAY</span>
  </div>
</template>

<style scoped>
.character-stage{position:relative;width:100%;height:100%;overflow:hidden;background:radial-gradient(circle at 50% 38%,rgba(73,220,255,.13),transparent 56%)}.character-stage[data-thinking="true"]{background:radial-gradient(circle at 50% 38%,rgba(251,191,36,.22),rgba(73,220,255,.14) 38%,transparent 68%);filter:saturate(1.22)}.character-stage[data-thinking="true"]::after{content:'THINKING · AGY';position:absolute;top:4px;left:50%;transform:translateX(-50%);color:#fbbf24;font:.48rem var(--font-mono);letter-spacing:.16em;text-shadow:0 0 10px rgba(251,191,36,.75);animation:thinking-label 1s steps(2,end) infinite;pointer-events:none}
.character-canvas{display:block;width:100%;height:100%;cursor:grab;touch-action:none}.character-canvas:active{cursor:grabbing}
.character-stage span{position:absolute;left:50%;bottom:5px;transform:translateX(-50%);color:var(--galaxy-hint);font:.44rem var(--font-mono);letter-spacing:.1em;white-space:nowrap;pointer-events:none}
@media(prefers-reduced-motion:reduce){.character-stage{background:transparent}}
@keyframes thinking-label{50%{opacity:.45}}
</style>
