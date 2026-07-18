# AGY-Assisted Code Review Checklist

> Codex is the authoritative reviewer. AGY self-score is advisory only; **AGY must never be treated as authoritative evidence or as having passed a task**. `CodexScore >= 90/100` and no blocking finding are required for PASS.

Codex là Orchestrator và authoritative reviewer. AGY là Implementer, phải tự test, tự chấm sơ bộ và báo cáo; `AgySelfScore` không thay thế `CodexScore`. Codex review trên diff và evidence độc lập, chỉ Codex mới quyết định PASS/FAIL.

Luồng bắt buộc: `Codex Task → AGY Implement → AGY Self-score → Codex Verify/Review/Score → PASS hoặc Fix Request`. Khi Codex yêu cầu sửa, AGY phải làm lại và gửi report vòng mới; task tiếp theo chỉ được mở sau Codex PASS.

## Gate

- [ ] Agent chủ cung cấp diff/file list và raw evidence command thực tế.
- [ ] Evidence được tạo trước khi AGY review; AGY không được tự tạo hoặc sửa evidence.
- [ ] Mỗi claim trong report có link tới file/line hoặc command output; claim chưa kiểm chứng ghi `Unverified`.
- [ ] Build Release PASS, không warning.
- [ ] Unit/integration/contract/architecture tests PASS.
- [ ] Cross-workspace/project isolation PASS.
- [ ] Secret scan PASS; không lưu raw API key/connection string/token.
- [ ] REST `/api/v1`, OpenAPI, Scalar và health checks PASS.
- [ ] MCP `stdio` handshake, schema, timeout/cancellation và denied capabilities PASS.
- [ ] Idempotency replay/conflict PASS.
- [ ] Audit có correlation/workspace/project/client/task context.
- [ ] UI smoke/visual QA ở breakpoint liên quan nếu UI nằm trong scope.

## AGY Self-score 100 (tham khảo)

| Hạng mục | Điểm |
| --- | ---: |
| Đúng nghiệp vụ và acceptance criteria | 25 |
| Kiến trúc, boundary và khả năng tái sử dụng | 20 |
| Security, authorization và project isolation | 15 |
| Test, verification và evidence | 20 |
| REST/MCP contract và compatibility | 10 |
| Maintainability, docs và conventions | 10 |
| **Tổng** | **100** |

## Codex Authoritative Score 100

- [ ] Codex chấm độc lập theo cùng rubric nhưng không sao chép điểm AGY.
- [ ] `CodexScore >= 90` mới đủ điều kiện PASS.
- [ ] `CodexScore < 90` bắt buộc tạo Fix Request cho AGY.
- [ ] Có objection hoặc Critical/Important finding thì bắt buộc FAIL/fixing dù điểm >=90.

## Automatic FAIL

- [ ] Critical finding chưa đóng.
- [ ] Scope violation hoặc cross-project data leak.
- [ ] Raw secret trong source/database/artifact.
- [ ] PASS không có command output/evidence thực tế.
- [ ] Agent tự approve kết quả cuối của chính nó.
- [ ] AGY self-score được dùng thay cho CodexScore.
- [ ] Codex mở task tiếp theo khi task hiện tại chưa PASS.

## Finding format

`[Severity] file:line — symptom; evidence-link-or-Unverified; required fix; owner; status; independent-verification`

## Required task report fields

- `TaskId`, `Iteration`, `Scope`, `AcceptanceCriteria`
- `FilesChanged`, `CommandsRun`, `EvidenceLinks`
- `AgySelfScore`, `AgyFindings`, `KnownLimitations`
- `CodexScore`, `CodexFindings`, `CodexDecision`
- `FixRequests`, `NextState`

## State machine

`planned → assigned → implementing → self_review → codex_review → passed`

`codex_review → fixing → implementing` khi `CodexScore < 90`, có objection, Critical/Important finding hoặc thiếu evidence. `blocked` chỉ dùng khi thiếu credential/quyết định/quyền hạn và phải báo human owner.

## Final sign-off

- [ ] AGY đã xử lý toàn bộ Codex Fix Request và gửi report vòng cuối.
- [ ] Codex đối chiếu raw command output, diff và AGY report.
- [ ] Codex ghi rõ `CodexScore`, `PASS` hoặc `FAIL`, ngày giờ và lý do.
- [ ] Task kế tiếp chỉ được tạo sau Codex `PASS`.
- [ ] Không dùng câu “AGY đã PASS” làm bằng chứng thay cho Codex review.
