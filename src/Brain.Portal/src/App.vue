<script setup lang="ts">
import { nextTick, ref } from 'vue'
import RobotCompanion from './components/RobotCompanion.vue'
import BrainLines3D from './components/BrainLines3D.vue'
const command = ref('Ready for coordination')
const metrics = [
  { label: 'Agents online', value: '03', tone: 'cyan' },
  { label: 'Context indexed', value: '98.4%', tone: 'violet' },
  { label: 'Evidence ready', value: '12', tone: 'success' },
  { label: 'Review queue', value: '04', tone: 'warning' }
]
const messages = ref([
  { from: 'Astra', text: 'Cockpit alignment is ready for review.', time: '09:42', tone: 'violet' },
  { from: 'Nova', text: 'Responsive pass completed on the portal lane.', time: '09:40', tone: 'cyan' },
  { from: 'Sentry', text: 'No API calls in this demo surface.', time: '09:38', tone: 'success' }
])
const draft = ref('')
const transcript = ref<HTMLElement | null>(null)
function runCommand() { command.value = 'Demo command queued   no API calls' }
async function sendMessage() {
  const text = draft.value.trim()
  if (!text) return
  const now = new Date()
  messages.value.push({ from: 'You', text, time: now.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }), tone: 'cyan' })
  draft.value = ''
  command.value = 'Message queued locally   no API calls'
  await nextTick()
  transcript.value?.scrollTo({ top: transcript.value.scrollHeight, behavior: 'smooth' })
}
function handleComposerKeydown(event: KeyboardEvent) {
  if (event.key === 'Enter' && !event.shiftKey) { event.preventDefault(); void sendMessage() }
}
</script>
<template>
  <div class="cockpit-shell">
    <header class="status-bar"><div class="brand"><span class="brand-orb" aria-hidden="true"></span><span>AGGROW <small>/ ASTRA NOVA</small></span></div><span class="status-live"><i aria-hidden="true"></i> SYSTEM NOMINAL</span><span class="status-meta">DEMO MODE   LOCAL MOCK</span><button class="icon-button" title="Open command menu" aria-label="Open command menu">CMD</button></header>
    <main class="cockpit-grid">
      <aside class="telemetry" aria-labelledby="telemetry-title"><p class="kicker">SYSTEM TELEMETRY</p><h1 id="telemetry-title">Astra Nova</h1><p class="muted">Coordination layer   v0.9</p><div class="metric-list"><article v-for="metric in metrics" :key="metric.label" class="metric"><span class="metric-label">{{ metric.label }}</span><strong :class="metric.tone">{{ metric.value }}</strong><span class="metric-bar" :class="metric.tone" aria-hidden="true"></span></article></div><div class="signal-card"><span class="signal-icon" aria-hidden="true">SIGNAL</span><div><strong>Signal integrity</strong><p>All channels stable</p></div></div></aside>
      <section class="core-panel" aria-labelledby="core-title"><div class="panel-heading"><div><p class="kicker">COORDINATION CORE</p><h2 id="core-title">Brain network</h2></div><span class="pill"><i aria-hidden="true"></i> Connected</span></div><div class="brain-core" role="img" aria-label="Astra Nova brain core with four connected orbit lanes"><BrainLines3D /><div class="orbit orbit-one"></div><div class="orbit orbit-two"></div><div class="orbit orbit-three"></div><div class="core-glow"><span class="core-mark" aria-hidden="true">  </span><strong>ASTRA</strong><small>CORE ACTIVE</small></div><span class="orbit-node node-a" aria-hidden="true"></span><span class="orbit-node node-b" aria-hidden="true"></span><span class="orbit-node node-c" aria-hidden="true"></span><span class="orbit-node node-d" aria-hidden="true"></span></div><p class="core-caption">Routing context <span>/</span> 04 lanes</p></section>
      <aside class="conversation" aria-labelledby="conversation-title"><div class="panel-heading"><div><p class="kicker">LIVE TRANSCRIPT</p><h2 id="conversation-title">Conversation</h2></div><span class="pill subtle">Mock feed</span></div><RobotCompanion /><div ref="transcript" class="message-list" aria-live="polite"><article v-for="(message, index) in messages" :key="`${message.time}-${index}`" class="message"><span class="avatar" :class="message.tone" aria-hidden="true">{{ message.from[0] }}</span><div><div class="message-meta"><strong>{{ message.from }}</strong><time>{{ message.time }}</time></div><p>{{ message.text }}</p></div></article></div><form class="chat-composer" @submit.prevent="sendMessage"><label class="sr-only" for="chat-draft">Nhập tin nhắn cho Astra</label><textarea id="chat-draft" v-model="draft" rows="2" maxlength="1000" placeholder="Nhắn cho Astra..." @keydown="handleComposerKeydown"></textarea><button class="send-button" type="submit" :disabled="!draft.trim()" aria-label="Gửi tin nhắn">Gửi</button></form></aside>
    </main>
    <footer class="command-strip"><span class="command-prompt" aria-hidden="true">></span><span class="command-text" role="status">{{ command }}</span><span class="command-hint">CTRL + ENTER</span><button type="button" class="run-button" @click="runCommand">Run demo</button></footer>
  </div>
</template>
<style scoped>
.cockpit-shell{min-height:100dvh;background:radial-gradient(circle at 50% 40%,var(--galaxy-radial) 0,transparent 42%),var(--galaxy-bg);color:var(--galaxy-text);font-family:var(--font-body);display:flex;flex-direction:column}.status-bar{height:56px;display:flex;align-items:center;gap:24px;padding:0 28px;border-bottom:1px solid var(--galaxy-border);background:var(--galaxy-overlay)}.brand{display:flex;align-items:center;gap:10px;font-weight:700;letter-spacing:.1em;font-size:.75rem}.brand small{color:var(--galaxy-text-muted);font-weight:500}.brand-orb{width:12px;height:12px;border-radius:50%;background:var(--galaxy-cyan);box-shadow:0 0 16px var(--galaxy-cyan)}.status-live{font:600 .67rem var(--font-mono);color:var(--galaxy-success);letter-spacing:.08em}.status-live i,.pill i{display:inline-block;width:6px;height:6px;border-radius:50%;background:currentColor;box-shadow:0 0 10px currentColor;margin-right:7px}.status-meta{margin-left:auto;color:var(--galaxy-text-muted);font: .65rem var(--font-mono);letter-spacing:.08em}.icon-button{background:none;border:0;color:var(--galaxy-text-muted);font-size:1.25rem}.cockpit-grid{display:grid;grid-template-columns:220px minmax(360px,1fr) 310px;gap:20px;max-width:1500px;width:100%;margin:0 auto;padding:28px}.telemetry,.core-panel,.conversation{background:color-mix(in srgb,var(--galaxy-surface) 88%,transparent);border:1px solid var(--galaxy-border);border-radius:var(--radius-lg);padding:22px}.kicker{margin:0 0 8px;color:var(--galaxy-cyan);font:600 .62rem var(--font-mono);letter-spacing:.14em}.telemetry h1,.panel-heading h2{margin:0;font-size:1.15rem;letter-spacing:-.02em}.muted,.core-caption{color:var(--galaxy-text-muted);font-size:.75rem}.metric-list{display:grid;gap:20px;margin-top:34px}.metric{display:grid;grid-template-columns:1fr auto;gap:8px}.metric-label{color:var(--galaxy-text-muted);font-size:.72rem}.metric strong{font:600 1rem var(--font-mono)}.metric strong.cyan{color:var(--galaxy-cyan)}.metric strong.violet{color:var(--galaxy-violet)}.metric strong.success{color:var(--galaxy-success)}.metric strong.warning{color:var(--galaxy-warning)}.metric-bar{grid-column:1/-1;height:2px;background:var(--galaxy-border);position:relative}.metric-bar:after{content:"";display:block;width:68%;height:100%;background:currentColor}.metric-bar.cyan{color:var(--galaxy-cyan)}.metric-bar.violet{color:var(--galaxy-violet)}.metric-bar.success{color:var(--galaxy-success)}.metric-bar.warning{color:var(--galaxy-warning)}.signal-card{display:flex;gap:10px;align-items:center;margin-top:40px;padding-top:18px;border-top:1px solid var(--galaxy-border)}.signal-icon{color:var(--galaxy-success);font-size:1.4rem}.signal-card strong{font-size:.76rem}.signal-card p{margin:3px 0 0;color:var(--galaxy-text-muted);font-size:.68rem}.panel-heading{display:flex;align-items:flex-start;justify-content:space-between}.pill{color:var(--galaxy-success);font: .65rem var(--font-mono);padding:6px 8px;border:1px solid color-mix(in srgb,var(--galaxy-success) 45%,transparent);border-radius:999px}.pill.subtle{color:var(--galaxy-text-muted);border-color:var(--galaxy-border)}.brain-core{position:relative;aspect-ratio:1;max-width:430px;margin:10px auto 0;display:grid;place-items:center}.orbit{position:absolute;border:1px solid color-mix(in srgb,var(--galaxy-cyan) 34%,transparent);border-radius:50%;transform:rotate(-22deg)}.orbit-one{inset:13%;}.orbit-two{inset:25%;border-color:color-mix(in srgb,var(--galaxy-violet) 45%,transparent);transform:rotate(64deg)}.orbit-three{inset:37%;border-color:color-mix(in srgb,var(--galaxy-magenta) 38%,transparent);transform:rotate(-56deg)}.core-glow{width:34%;aspect-ratio:1;border-radius:50%;display:grid;place-items:center;align-content:center;background:radial-gradient(circle,var(--core-light) 0,var(--core-cyan) 16%,var(--core-violet) 48%,var(--core-deep) 72%,transparent 73%);box-shadow:0 0 55px var(--core-glow),0 0 110px var(--core-halo);color:var(--core-ink)}.core-mark{font-size:1.7rem}.core-glow strong{font:700 .72rem var(--font-mono);letter-spacing:.12em}.core-glow small{font:600 .48rem var(--font-mono);letter-spacing:.15em}.orbit-node{position:absolute;width:9px;height:9px;border-radius:50%;box-shadow:0 0 16px currentColor}.node-a{top:13%;left:27%;color:var(--galaxy-cyan);background:currentColor}.node-b{top:31%;right:15%;color:var(--galaxy-violet);background:currentColor}.node-c{bottom:16%;right:29%;color:var(--galaxy-magenta);background:currentColor}.node-d{bottom:29%;left:13%;color:var(--galaxy-success);background:currentColor}.core-caption{text-align:center;margin:0}.core-caption span{color:var(--galaxy-cyan);padding:0 6px}.message-list{display:grid;gap:18px;margin-top:26px}.message{display:flex;gap:10px}.avatar{width:26px;height:26px;display:grid;place-items:center;border-radius:50%;font:600 .7rem var(--font-mono);flex:none}.avatar.violet{background:var(--alpha-violet);color:var(--galaxy-violet)}.avatar.cyan{background:var(--alpha-cyan);color:var(--galaxy-cyan)}.avatar.success{background:var(--alpha-success);color:var(--galaxy-success)}.message-meta{display:flex;gap:10px;align-items:center;font-size:.72rem}.message-meta time{color:var(--galaxy-text-muted);font: .6rem var(--font-mono)}.message p{margin:4px 0 0;color:var(--galaxy-text-muted);font-size:.72rem;line-height:1.45}.compose{margin-top:24px;width:100%;padding:10px;background:transparent;border:1px solid var(--galaxy-border);border-radius:var(--radius-sm);color:var(--galaxy-text-muted);font-size:.72rem;text-align:left}.command-strip{margin-top:auto;display:flex;align-items:center;gap:14px;padding:14px 28px;border-top:1px solid var(--galaxy-border);background:var(--galaxy-overlay)}.command-prompt{color:var(--galaxy-cyan);font:700 1rem var(--font-mono)}.command-text{font: .72rem var(--font-mono);color:var(--galaxy-text-muted)}.command-hint{margin-left:auto;color:var(--galaxy-hint);font: .6rem var(--font-mono)}.run-button{border:1px solid var(--galaxy-cyan);border-radius:var(--radius-sm);background:var(--alpha-cyan-soft);color:var(--galaxy-cyan);padding:7px 12px;font-size:.68rem}@media(max-width:1050px){.cockpit-grid{grid-template-columns:190px minmax(300px,1fr)}.conversation{grid-column:1/-1}.message-list{grid-template-columns:repeat(3,1fr)}}@media(max-width:700px){.status-bar{padding:0 16px;gap:12px}.status-meta{display:none}.cockpit-grid{grid-template-columns:1fr;padding:16px}.telemetry{order:2}.core-panel{order:1}.conversation{order:3}.metric-list{grid-template-columns:repeat(2,1fr);gap:16px;margin-top:22px}.signal-card{margin-top:22px}.message-list{grid-template-columns:1fr}.command-strip{padding:12px 16px}.command-hint{display:none}}@media(prefers-reduced-motion:reduce){*{scroll-behavior:auto!important;transition:none!important;animation:none!important}}
</style>
<style scoped>
/* CR-015: full-width transcript with an actual local chat composer. */
.cockpit-grid { max-width: none; width: 100%; padding-inline: clamp(16px, 2.2vw, 36px); }
.conversation { width: 100%; min-width: 0; }
.chat-composer { display: grid; grid-template-columns: minmax(0, 1fr) auto; gap: 8px; margin-top: 14px; flex: none; }
.chat-composer textarea { width: 100%; min-height: 42px; resize: none; padding: 10px 11px; border: 1px solid var(--galaxy-border); border-radius: var(--radius-sm); background: var(--galaxy-bg); color: var(--galaxy-text); font: .72rem/1.4 var(--font-body); }
.chat-composer textarea::placeholder { color: var(--galaxy-hint); }
.chat-composer textarea:focus-visible, .send-button:focus-visible { outline: 2px solid var(--focus-ring); outline-offset: 2px; }
.send-button { align-self: stretch; min-width: 52px; border: 1px solid var(--galaxy-cyan); border-radius: var(--radius-sm); background: var(--alpha-cyan-soft); color: var(--galaxy-cyan); font: 600 .68rem var(--font-mono); cursor: pointer; }
.send-button:hover:not(:disabled) { background: var(--alpha-cyan); }
.send-button:disabled { cursor: not-allowed; opacity: .42; }
.sr-only { position: absolute; width: 1px; height: 1px; padding: 0; margin: -1px; overflow: hidden; clip: rect(0,0,0,0); white-space: nowrap; border: 0; }
@media (max-width: 700px) { .cockpit-grid { padding-inline: 16px; } .chat-composer { grid-template-columns: minmax(0, 1fr) auto; } }
</style>
<style scoped>
.brain-core{isolation:isolate;overflow:hidden}.brain-core>.brain-lines-3d{z-index:0}.brain-core>.orbit,.brain-core>.core-glow,.brain-core>.orbit-node{z-index:1}.brain-core>.core-glow{position:relative}
</style>
<style scoped>
.cockpit-shell{min-width:0;max-width:100vw}
.core-caption{overflow-wrap:anywhere;text-align:center}
 :global(*),:global(*::before),:global(*::after){box-sizing:border-box}
@media(max-width:700px){.status-bar{flex-wrap:wrap;overflow:hidden}.icon-button{display:none}.cockpit-grid,.core-panel{min-width:0;width:100%;max-width:100vw;box-sizing:border-box;overflow:hidden}.brain-core{width:100%;max-width:100%}.core-caption{display:block;width:100%;max-width:100%;padding:0 12px;white-space:normal;word-break:break-word}}
@media(max-width:375px){.core-caption{font-size:.62rem;line-height:1.35}}
</style>
<style scoped>
:global(html),:global(body),:global(#app){overflow-x:clip;min-width:0}
@media(max-width:700px){.status-bar{flex-wrap:wrap;height:auto;min-height:56px;padding:10px 16px}.status-meta{display:none}.cockpit-grid{min-width:0;width:100%;padding:16px}.core-panel{width:100%;min-width:0}.brain-core{width:100%;max-width:360px}.command-strip{min-width:0;flex-wrap:wrap}}
</style>
<style scoped>
/* CR-013: one-screen command deck; only transcript may scroll internally. */
.cockpit-shell{height:100dvh;min-height:0;overflow:hidden}
.status-bar{flex:0 0 56px}
.cockpit-grid{flex:1;min-height:0;overflow:hidden;grid-template-rows:minmax(0,1fr)}
.telemetry,.core-panel,.conversation{min-height:0;overflow:hidden;display:flex;flex-direction:column}
.metric-list{min-height:0;overflow:auto}
.conversation .message-list{min-height:0;overflow-y:auto;overscroll-behavior:contain;padding-right:4px}
.conversation .compose{flex:none}
.command-strip{flex:0 0 54px}
.core-panel{align-items:stretch}
.brain-core{flex:1 1 auto;width:min(100%,620px);min-height:280px;max-width:620px;align-self:center}
.core-caption{flex:none}
@media(max-width:1050px) and (min-width:701px){.conversation{max-height:34dvh}.conversation .message-list{grid-template-columns:repeat(3,1fr)}}
@media(max-width:1050px) and (min-width:701px){.brain-core{min-height:240px}}
@media(max-width:700px){.cockpit-shell{height:auto;min-height:100dvh;overflow:visible}.status-bar,.command-strip{flex-basis:auto}.cockpit-grid{overflow:visible;display:flex;flex-direction:column}.telemetry,.core-panel,.conversation{overflow:visible}.conversation .message-list{max-height:180px}.robot-companion{height:100px}.brain-core{min-height:260px;max-width:360px;width:100%;flex:none}}
</style>
