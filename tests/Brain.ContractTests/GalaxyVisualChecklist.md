# Galaxy Portal visual checklist

- Tokens are defined in `src/Brain.Portal/src/styles/galaxy-tokens.css`; components consume named variables.
- `GalaxyShell` exposes navigation and workspace scope as props, and emits navigation events without data access.
- Status text is paired with a semantic marker; selected navigation uses `aria-current`.
- Focus-visible rings are available through `.galaxy-focus`; menu exposes `aria-expanded` and `aria-controls`.
- At 320/375/414/768px rail collapses, content stays within viewport, and primary controls remain usable.
- `prefers-reduced-motion: reduce` removes transitions and animations.
- Loading/empty/error data states remain feature-owned; `TaskOrbitCard` renders error recovery via `retry` emit.
