# AGGROW Brain · Galaxy UI/UX Design Brief

<!-- Hallmark · pre-emit critique: P5 H5 E4 S5 R4 V4 -->

## 1. Direction and guardrails

Galaxy is a deep-space operations console: near-black navy canvas, restrained star-field texture, and cyan/violet/magenta accents used as semantic signals rather than decoration. The UI should feel calm and navigable at high information density, not like a game HUD. Existing routes, permissions, API contracts and domain wording remain unchanged; this document specifies only presentation and interaction.

Recommended design approach: a **layered command deck**. A persistent left rail establishes orientation; a compact top bar carries workspace, scope and global actions; the main canvas uses one dominant work surface plus contextual side panels. This is preferable to equal-card dashboards because it creates a clear scan path and preserves space for tables, audit trails and error recovery.

Alternatives considered:

1. Full glassmorphism: visually rich, but contrast and performance risks are high.
2. Flat enterprise dark mode: safest, but loses Galaxy identity.
3. Layered command deck (recommended): uses opaque surfaces, thin luminous borders and sparse gradients only where they reinforce hierarchy.

## 2. Information hierarchy

1. **Orientation**: product/workspace name, current scope, breadcrumb and active navigation item.
2. **Decision**: page title, one-sentence purpose, primary action and blocking alerts.
3. **Work surface**: project/context list, detail panel, table or timeline depending on route.
4. **Evidence**: status, timestamps, correlation IDs, audit events and provenance.
5. **Recovery**: inline validation, retry, permission guidance and empty-state next action.

Use a single primary CTA per view. Secondary actions remain text or outline buttons. Never rely on glow, color, or icons alone to communicate status.

## 3. Token foundation

All implementation values must map to named tokens; no ad-hoc hex values in components.

| Token | Value / intent |
|---|---|
| `--galaxy-bg` | `#070B18`, page background |
| `--galaxy-surface` | `#10182B`, primary work surface |
| `--galaxy-surface-raised` | `#17213A`, focused/raised surface |
| `--galaxy-border` | `#2A3858`, default divider |
| `--galaxy-text` | `#F3F7FF`, primary text |
| `--galaxy-text-muted` | `#AAB7D1`, secondary text |
| `--galaxy-cyan` | `#39D6FF`, action/link/info accent |
| `--galaxy-violet` | `#9B8CFF`, selected/navigation accent |
| `--galaxy-magenta` | `#F05BCE`, attention/highlight accent |
| `--galaxy-success` | `#58E0A8`, success |
| `--galaxy-warning` | `#F6C85F`, warning |
| `--galaxy-danger` | `#FF6B8A`, error/destructive |
| `--focus-ring` | `#FFFFFF` outer 2px + `--galaxy-cyan` inner 2px |
| `--radius-sm/md/lg` | `6px / 10px / 16px`; avoid pill saturation |
| `--space-*` | 4px base scale: 4, 8, 12, 16, 24, 32, 48 |

Accent text and controls must meet WCAG AA (4.5:1 normal text, 3:1 large text/UI boundaries) against their actual surface. If a token fails on `--galaxy-bg`, use the raised surface or a lighter text variant.

## 4. Interaction and state model

Every async surface defines: initial, loading, populated, empty, error, permission-denied and stale/offline states. Loading uses skeleton blocks with a text label for screen readers; avoid indefinite spinners. Errors include a plain-language cause, correlation ID when available, and retry/action path.

State redundancy requirements:

- Status badge = text label + icon + color; color is never the only cue.
- Selected navigation = text weight/indicator + `aria-current`, not glow alone.
- Sort/filter = visible chips or labels plus control state.
- Destructive action = explicit verb and confirmation copy; no icon-only delete.

Keyboard: logical tab order follows hierarchy; all rail items, table rows, dialogs and menus are operable without a pointer. Focus is always visible with `--focus-ring`; focus must not be clipped by overflow containers. Escape closes transient layers, and returning focus is deterministic.

Motion: default to short opacity/position transitions (120–180ms) for state feedback only. No parallax or perpetual star animation. Under `prefers-reduced-motion: reduce`, remove transforms, shimmer and auto-advancing transitions while preserving instant state changes.

## 5. Screen inventory

| Screen | Primary surface | Key states / notes |
|---|---|---|
| Workspace landing | project/context navigator with recent activity | loading, no projects, scoped-empty, authorization error |
| Project list | filterable table/list | sort/filter, pagination, stale data, retry |
| Project context detail | split work surface: summary + evidence timeline | missing context, permission denied, audit event expansion |
| Audit trail | chronological event table/timeline | empty range, long IDs with copy action, export unavailable |
| Error/problem view | focused recovery panel | correlation ID, retry, support/escalation guidance |
| Global command/search | modal command palette | keyboard-first, no results, permission-filtered results |

Responsive behavior: at 320/375/414px the rail collapses to a labeled menu trigger; tables switch to stacked key/value rows; split panels become sequential sections. At 768px, retain two columns only where each column remains at least 280px. No horizontal scrolling for primary tasks.

## 6. Component and content rules

- Prefer one substantial surface over grids of three identical cards.
- Use monospace only for IDs, timestamps and machine values; never for prose.
- Keep labels sentence case and action-oriented (e.g., “Retry request”, not “Retry”).
- Use icon libraries already approved by the host app; pair every icon with accessible text or an explicit label.
- Star-field texture is a low-contrast background layer (`opacity <= 0.12`) and must not reduce text contrast.
- Never invent metrics, testimonials, “live” counts or fake telemetry.

## 7. Acceptance checklist

- [ ] Deep-space palette with cyan/violet/magenta accents is tokenized.
- [ ] All status and selection states have text/icon redundancy.
- [ ] WCAG AA contrast is verified for text, controls and focus rings.
- [ ] Keyboard navigation, Escape handling and focus return are specified.
- [ ] Reduced-motion behavior removes decorative animation.
- [ ] Loading, empty, error, permission and stale states exist for each screen.
- [ ] Layout rules are explicit for 320/375/414/768px widths.
- [ ] No API, route, permission or domain changes are implied.

