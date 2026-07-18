# Task usable MVP report

Implemented a local-only vertical slice for submitting and polling orchestration tasks.

- API registers the existing `FileTaskQueue` and exposes `POST /api/v1/tasks`, `GET /api/v1/tasks/{id}`, and `GET /health/live`.
- Added `scripts/brain-task.ps1` client with polling and terminal-state handling.
- README documents API/worker commands, shared `AGY_QUEUE_FILE`, and Docker Compose dependencies.

Verification: `dotnet build Brain.slnx` and `dotnet test tests/Brain.UnitTests/Brain.UnitTests.csproj`.

Scope is intentionally unauthenticated and local-only. Codex review is required before production use.
