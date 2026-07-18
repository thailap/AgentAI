# AGY Multi-Agent Policy

## Roles

- `AGY-Coordinator`: nhận task từ Codex, phân rã, cấp scope, fan-out/fan-in, merge và gửi report hợp nhất.
- `AGY-Implementer`: viết code/test trong owned files, không tự mở rộng scope.
- `AGY-UIUX`: design brief, visual system, interaction states; dùng Hallmark + Design Taste và chờ Codex duyệt brief.
- `AGY-TestQA`: test, browser/visual QA, security/isolation checks; không sửa business logic ngoài task được giao.
- `AGY-Docs`: cập nhật BRD/plan/report/checklist, không tự đổi API contract.

## Parallelism

Fan-out chỉ hợp lệ khi task độc lập và file ownership không giao nhau. API contract/schema, migration và shared token có một owner duy nhất hoặc chạy tuần tự. Mọi sub-agent có `AgentId`, `ParentTaskId`, `OwnedFiles`, `ForbiddenFiles`, `BranchOrWorktree`, `AcceptanceCriteria` và `EvidencePath`.

## Fan-in

Coordinator kiểm tra conflict, diff và dependency rồi mới merge. Không coi self-score/report con là PASS. Sau merge phải chạy verification hợp nhất và gửi một report cho Codex.

## Retry

CodexScore < 90, objection, scope violation, missing evidence hoặc Critical/Important finding đều chuyển task về `fixing`. Coordinator reassign đúng sub-agent hoặc tạo sub-agent mới; vòng lặp tiếp tục đến Codex PASS hoặc blocker được human owner xác nhận.

## Skill routing

| Task | Skill bắt buộc |
| --- | --- |
| Brainstorm/design gate | `using-superpowers`, `brainstorming` |
| Backend/domain/API | `writing-plans`, `test-driven-development`, `verification-before-completion` |
| UI/UX/visual direction | `hallmark`, `design-taste-frontend`, `brainstorming` |
| Browser visual QA | `browser` hoặc `playwright`, `verification-before-completion` |
| Code review | `requesting-code-review`, `receiving-code-review` |

Chỉ cài skill mới khi catalog hiện tại không có skill bao phủ yêu cầu; việc cài phải được ghi trong task và không được tự thay đổi runtime contract.

