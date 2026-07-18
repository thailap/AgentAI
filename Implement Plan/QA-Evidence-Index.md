# QA Evidence Index

## Naming contract

Every verification artifact uses:

`evidence/<phase>/<task>/<timestamp>-<check>.json|txt|png`

Use UTC timestamps (`yyyyMMddTHHmmssZ`) and stable lowercase check names. Evidence is immutable after creation; corrections create a new timestamped artifact.

## Required evidence set

- Raw command output: exact command, working directory, exit code, and output (`.txt`).
- Diff: commit SHA/range and changed-file list (`.json` or `.txt`).
- AGY report: self-score, findings, limitations, and links to raw evidence.
- Codex report: independent score, objections/findings, decision and sign-off.
- Visual QA screenshots (`.png`) when UI is in scope.

## Link rules

Reports must link each claim to a repository-relative evidence path or mark it `Unverified`. A self-score never substitutes for Codex evidence or Codex decision. Do not claim that AGY passed a task; only Codex may record `PASS` after independent verification.

## Index template

| Task | Artifact | Type | Producer | Status |
| --- | --- | --- | --- | --- |
| `<task-id>` | `evidence/<phase>/<task>/<timestamp>-<check>.txt` | raw command | runner | recorded |
| `<task-id>` | `evidence/<phase>/<task>/<timestamp>-agy-report.json` | AGY report | AGY | advisory |
| `<task-id>` | `evidence/<phase>/<task>/<timestamp>-codex-report.json` | Codex report | Codex | authoritative |
