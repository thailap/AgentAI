# AGY Agent Task Template

- `AgentId`: `AGY-...`
- `ParentTaskId`: `TASK-...`
- `ScopeManifest`: explicit in-scope/out-of-scope behavior
- `OwnedFiles`: unique files exclusively writable by this agent
- `ForbiddenFiles`: files this agent must not modify
- `BranchOrWorktree`: isolated branch/worktree identifier
- `AcceptanceCriteria`: measurable completion checks
- `Commands`: exact commands to run
- `EvidencePath`: `evidence/<phase>/<task>/...`
- `AgySelfScore`: 0-100 advisory score
- `CodexScore`: independent Codex score (initially `Unverified`)
- `NextState`: `self_review|codex_review|fixing|passed|blocked`

Report must include findings, limitations, changed files, command output and links to immutable evidence.
