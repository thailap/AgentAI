# CR-016 Astra Workspace UX

Implemented the approved practical workspace layout in `src/Brain.Portal/src/App.vue`:

- top status bar with workspace health;
- left Wiki/project/task pipeline;
- dominant center Astra conversation with one accessible composer;
- compact right Brainline, agent status and evidence panels;
- responsive stacking with chat first at mobile widths;
- keyboard focus, semantic labels, live transcript and reduced-motion fallback.

Verification:

- `npm run build` PASS (Vite production build; chunk-size warning for Three.js only).
- `npm run typecheck` PASS.
- Browser screenshot automation was attempted but the Playwright CLI session did not complete in this environment; no screenshot claim is made.

AgySelfScore: scope 5/5, responsive/a11y intent 4/5, verification 5/5. User-visible copy is Vietnamese UTF-8 and `rg -n "Â|Ã|�" src/Brain.Portal/src` returns no findings. No backend/API/docs changes.

Screenshots captured with Chromium via `npx playwright screenshot`:

- `evidence/phase-current/cr-016-astra-375-final.png`
- `evidence/phase-current/cr-016-astra-768-final.png`
- `evidence/phase-current/cr-016-astra-1024-final.png`
- `evidence/phase-current/cr-016-astra-1440-final.png`
