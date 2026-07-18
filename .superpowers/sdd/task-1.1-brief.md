# Task 1.1: Domain identifiers và workspace/project model

Read plan Task 1.1 and design spec. Create typed IDs and domain factories:
- `src/Brain.SharedKernel/Ids/WorkspaceId.cs`
- `src/Brain.SharedKernel/Ids/ProjectId.cs`
- `src/Brain.Domain/Workspaces/Workspace.cs`
- `src/Brain.Domain/Projects/Project.cs`
- `tests/Brain.UnitTests/Domain/WorkspaceProjectTests.cs`

Interfaces: `Workspace.Create(WorkspaceId,string,string)` and `Project.Create(ProjectId,WorkspaceId,string,string)`. Slug is normalized, unique within workspace at persistence layer later, names/slugs blank are rejected, and Project always requires explicit WorkspaceId. Use immutable/encapsulated domain objects; do not add persistence or API behavior in this task.

TDD is mandatory: write minimal tests first, run them and capture expected RED output, implement minimal code, run filtered and full unit tests. Save raw outputs under `evidence/phase-1/task-1.1/`, write `.superpowers/sdd/task-1.1-report.md` with AgySelfScore, files, commands, outputs, concerns and commit SHA. If the domain contract requires a BRD/CR change, create `docs/changes/CR-<next>-...md` and update BRD version before implementation. Preserve unrelated changes.
