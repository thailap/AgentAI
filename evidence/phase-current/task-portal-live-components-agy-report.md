# Portal live presentation components

Added four reusable, props-only Vue components:

- `TaskStateBadge.vue`: typed orchestration states including `waiting_codex`, `fixing`, and `blocked`, with redundant text and marker.
- `AgentHeartbeatCard.vue`: online/idle/offline heartbeat state and optional last-seen/detail.
- `EvidenceSummary.vue`: accessible progress summary with empty-safe math.
- `TaskPipelineList.vue`: typed task list with select emit and empty state.

No `App.vue`, backend, API, router, or mock data was changed. All visible copy is Vietnamese UTF-8. Components include focus-visible styling and token-based colors.

Verification: `npm run build` PASS (only existing Three.js chunk-size warning); `npm run typecheck` PASS.

AgySelfScore: component contracts 5/5, accessibility/state coverage 4/5, verification 5/5. Codex visual review remains external and is not self-passed.
