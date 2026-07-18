# Task 0.3: AGY multi-agent orchestration policy

Read the implementation plan Task 0.3 and `Implement Plan/AGY-Multi-Agent-Policy.md`. Create/complete the policy, task template and dependency graph files if needed: `Implement Plan/AGY-Multi-Agent-Policy.md`, `Implement Plan/AGY-Agent-Task-Template.md`, `Implement Plan/AGY-Agent-Dependency-Graph.md`.

Policy must define roles AGY-Coordinator, AGY-Implementer, AGY-UIUX, AGY-TestQA, AGY-Docs; fan-out only for independent tasks; unique owned/forbidden files; fan-in conflict check, merged verification and one report to Codex; retry/reassign states; and skill routing. Task template must include AgentId, ParentTaskId, ScopeManifest, OwnedFiles, ForbiddenFiles, BranchOrWorktree, AcceptanceCriteria, Commands, EvidencePath, AgySelfScore, CodexScore and NextState. Dependency graph must show API/UI/test example with no duplicate ownership and explicit ordering.

Validate with PowerShell scans for all required fields/roles and a duplicate-ownership check on the example graph. Write `.superpowers/sdd/task-0.3-report.md` with AgySelfScore, actual command outputs, files and commit SHA; commit. Preserve code/BRD/CR files.
