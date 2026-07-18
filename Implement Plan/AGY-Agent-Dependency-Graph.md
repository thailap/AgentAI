# AGY Agent Dependency Graph

```text
AGY-Coordinator
  ├─ AGY-Implementer-API (owns src/Brain.Api/**)
  ├─ AGY-UIUX (owns docs/ui/**)
  └─ AGY-TestQA (owns tests/**; runs after API and UIUX)
         ↓
   Coordinator fan-in conflict check → merged verification → one report to Codex
```

Ordering: API and UIUX may fan out because ownership is disjoint. TestQA starts only after both complete. No file is owned by more than one agent; forbidden files are the union of other agents' owned files.

Example ownership validation:

```powershell
$owners = @{
  'AGY-Implementer-API' = @('src/Brain.Api/**')
  'AGY-UIUX' = @('docs/ui/**')
  'AGY-TestQA' = @('tests/**')
}
if (($owners.Values | ForEach-Object { $_ }) | Group-Object | Where-Object Count -gt 1) { throw 'Duplicate ownership' }
```
