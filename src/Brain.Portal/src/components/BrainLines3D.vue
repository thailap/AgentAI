<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import type * as ThreeTypes from 'three'

const props = withDefaults(defineProps<{ reducedMotion?: boolean }>(), { reducedMotion: false })
const host = ref<HTMLElement | null>(null)
let renderer: ThreeTypes.WebGLRenderer | undefined
let frame = 0
let resizeObserver: ResizeObserver | undefined
let disposed = false

onMounted(async () => {
  if (!host.value || disposed) return
  try {
    const THREE = await import('three')
    const root = host.value
    if (disposed || !root) return

    const scene = new THREE.Scene()
    const camera = new THREE.PerspectiveCamera(34, 1, 0.1, 50)
    camera.position.set(0, 0, 8)

    renderer = new THREE.WebGLRenderer({ alpha: true, antialias: true, powerPreference: 'low-power' })
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 1.6))
    renderer.setClearColor(0x000000, 0)
    renderer.domElement.setAttribute('aria-hidden', 'true')
    renderer.domElement.className = 'brain-lines-canvas'
    root.appendChild(renderer.domElement)

    const group = new THREE.Group()
    scene.add(group)
    const colors = [0x43e8ff, 0x9b7bff, 0xff63d8, 0x55f0a6]
    const endpoints = [
      new THREE.Vector3(-2.4, 1.25, 0), new THREE.Vector3(2.4, 1.18, 0.1),
      new THREE.Vector3(-2.6, -1.25, -0.1), new THREE.Vector3(2.55, -1.1, 0),
      new THREE.Vector3(-1.9, 2.1, -0.2), new THREE.Vector3(1.9, 2.05, 0)
    ]

    for (let i = 0; i < endpoints.length; i += 2) {
      const curve = new THREE.CatmullRomCurve3([
        endpoints[i], new THREE.Vector3(0, (i < 4 ? (i % 4 ? -0.2 : 0.3) : 1.2), -0.2), endpoints[i + 1]
      ])
      const points = curve.getPoints(36)
      const geometry = new THREE.BufferGeometry().setFromPoints(points)
      const material = new THREE.LineBasicMaterial({ color: colors[i / 2], transparent: true, opacity: 0.62 })
      group.add(new THREE.Line(geometry, material))
    }

    const nodeGeometry = new THREE.SphereGeometry(0.075, 8, 8)
    endpoints.forEach((position, index) => {
      const node = new THREE.Mesh(nodeGeometry, new THREE.MeshBasicMaterial({ color: colors[index % colors.length] }))
      node.position.copy(position)
      group.add(node)
    })

    const particleCount = window.innerWidth < 700 ? 36 : 72
    const particlePositions = new Float32Array(particleCount * 3)
    for (let i = 0; i < particleCount; i++) {
      const angle = (i / particleCount) * Math.PI * 2
      const radius = 1.8 + (i % 7) * 0.11
      particlePositions[i * 3] = Math.cos(angle) * radius
      particlePositions[i * 3 + 1] = Math.sin(angle) * radius * 0.66
      particlePositions[i * 3 + 2] = (i % 5) * 0.08 - 0.16
    }
    const particles = new THREE.BufferGeometry()
    particles.setAttribute('position', new THREE.BufferAttribute(particlePositions, 3))
    group.add(new THREE.Points(particles, new THREE.PointsMaterial({ color: 0x71dfff, size: 0.035, transparent: true, opacity: 0.8 })))

    const resize = () => {
      const width = Math.max(root.clientWidth, 1)
      const height = Math.max(root.clientHeight, 1)
      camera.aspect = width / height
      camera.updateProjectionMatrix()
      renderer?.setSize(width, height, false)
    }
    resizeObserver = new ResizeObserver(resize)
    resizeObserver.observe(root)
    resize()

    const animate = (time: number) => {
      if (!renderer) return
      if (!props.reducedMotion && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) group.rotation.y = Math.sin(time * 0.00018) * 0.08
      renderer.render(scene, camera)
      frame = requestAnimationFrame(animate)
    }
    frame = requestAnimationFrame(animate)
  } catch (error) {
    console.info('BrainLines3D fallback: WebGL context unavailable', error)
  }
})

onBeforeUnmount(() => {
  disposed = true
  cancelAnimationFrame(frame)
  resizeObserver?.disconnect()
  renderer?.dispose()
  renderer?.domElement.remove()
  renderer = undefined
})
</script>

<template>
  <div ref="host" class="brain-lines-3d" aria-hidden="true">
    <span class="brain-lines-fallback">Brain line network: Astra, Knowledge, Agents, Evidence</span>
  </div>
</template>

<style scoped>
.brain-lines-3d{position:absolute;inset:0;pointer-events:none;z-index:0;opacity:.92;mix-blend-mode:screen}.brain-lines-canvas{display:block;width:100%;height:100%}.brain-lines-fallback{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0)}
@media (max-width:700px){.brain-lines-3d{opacity:.7}}
@media (prefers-reduced-motion:reduce){.brain-lines-3d{opacity:.65}}
</style>
