# CR-001 — Multi-agent AGY execution và Codex authoritative review

## Metadata

- Date: 2026-07-18
- Status: Approved for implementation
- Requested by: Project owner
- Affected BRD: `docs/AGGROW-Brain-Wiki-BRD.md`
- Affected plan: `Implement Plan/2026-07-18-brain-multi-project-implementation-plan.md`

## Change

Codex là Orchestrator/Task Owner: nhận yêu cầu, phân tích, lập plan, tạo task, review và chấm `CodexScore`. AGY là Implementer: nhận task có scope, triển khai, chạy test/evidence, tự chấm `AgySelfScore` và gửi report. AGY Coordinator được phép fan-out sub-agent cho task độc lập; Coordinator phải fan-in, kiểm tra conflict và gửi merged report.

`CodexScore >= 90/100`, không còn objection/Critical finding và evidence độc lập PASS là điều kiện PASS. Nếu không đạt, Codex tạo Fix Request; AGY làm lại và gửi report vòng mới. Codex chỉ tạo task phụ thuộc tiếp theo sau PASS.

## Impact

- Thêm role/metadata: `AGY-Coordinator`, `AgentId`, `ParentTaskId`, `ScopeManifest`, `OwnedFiles`, `ForbiddenFiles`, `AgySelfScore`, `CodexScore`, `Iteration`.
- Thêm state loop: `planned → assigned → implementing → self_review → codex_review → passed` hoặc `fixing/blocked`.
- Không thay đổi business data contract của Workspace/Project; chỉ thay đổi orchestration/governance.

## Acceptance

- Plan, checklist và BRD mô tả cùng một workflow.
- Report AGY và report Codex tách riêng; AGY score không thể thay Codex score.
- Có regression test/evidence cho mỗi Fix Request.
- Không mở task tiếp theo khi task hiện tại chưa Codex PASS.
