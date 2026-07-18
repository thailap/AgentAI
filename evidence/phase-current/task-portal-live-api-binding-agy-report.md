# Astra Portal API binding

Implemented a scoped Portal API client and `useLiveTasks` composable. The client requires explicit `VITE_BRAIN_API_BASE`, `VITE_BRAIN_WORKSPACE_ID`, and `VITE_BRAIN_PROJECT_ID`; it sends scope query parameters and never embeds secrets or cross-scope defaults. The composable provides loading, offline, empty and error state, abort cleanup, and live task titles feed the existing pipeline.

Verification: `npm run build` PASS; `npm run typecheck` PASS. Existing Three.js chunk-size warning only. Vietnamese UTF-8 copy retained.

JARVIS parity checkpoint: parity limited to presentation-level live status and context surfaces; no JARVIS source, backend contract, router, or cockpit behavior copied.

AgySelfScore: scope 5/5, scope safety 5/5, UX state coverage 4/5, verification 4/5. Codex visual review remains external.
