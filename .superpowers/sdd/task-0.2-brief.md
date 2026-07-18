# Task 0.2: Checklist và review template

Read the implementation plan section Task 0.2. Create/complete `Implement Plan/AGY-Code-Review-Checklist.md` and `Implement Plan/QA-Evidence-Index.md`.

The checklist must enforce Codex authoritative review: AGY self-score is advisory; CodexScore is independent and `>=90/100` is required for PASS; Critical/Important, objection, missing evidence or scope/security failure blocks PASS. Include required task report fields, state machine, final sign-off and finding format. Evidence index must define naming `evidence/<phase>/<task>/<timestamp>-<check>.json|txt|png`, raw command output, diff, AGY report and Codex report links.

TDD applies to behavior only; this task is documentation/configuration and may be implemented directly. Validate with PowerShell scans for required phrases and banned claims (no `AGY đã PASS` as authoritative evidence), UTF-8 read, and markdown link/path checks. Preserve existing BRD/CR/code. Write `.superpowers/sdd/task-0.2-report.md` with AgySelfScore, commands/output summary, files and commit SHA; commit changes.
