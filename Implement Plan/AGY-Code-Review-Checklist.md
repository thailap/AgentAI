# AGY Code Review Checklist

## Gate

- [ ] Agent chủ cung cấp diff/file list và evidence command thực tế.
- [ ] Build Release PASS, không warning.
- [ ] Unit/integration/contract/architecture tests PASS.
- [ ] Cross-workspace/project isolation PASS.
- [ ] Secret scan PASS; không lưu raw API key/connection string/token.
- [ ] REST `/api/v1`, OpenAPI, Scalar và health checks PASS.
- [ ] MCP `stdio` handshake, schema, timeout/cancellation và denied capabilities PASS.
- [ ] Idempotency replay/conflict PASS.
- [ ] Audit có correlation/workspace/project/client/task context.
- [ ] UI smoke/visual QA ở breakpoint liên quan nếu UI nằm trong scope.

## Score 100

| Hạng mục | Điểm |
| --- | ---: |
| Đúng nghiệp vụ và acceptance criteria | 25 |
| Kiến trúc, boundary và khả năng tái sử dụng | 20 |
| Security, authorization và project isolation | 15 |
| Test, verification và evidence | 20 |
| REST/MCP contract và compatibility | 10 |
| Maintainability, docs và conventions | 10 |
| **Tổng** | **100** |

## Automatic FAIL

- [ ] Critical finding chưa đóng.
- [ ] Scope violation hoặc cross-project data leak.
- [ ] Raw secret trong source/database/artifact.
- [ ] PASS không có command output/evidence thực tế.
- [ ] Agent tự approve kết quả cuối của chính nó.

## Finding format

`[Severity] file:line — symptom; evidence; required fix; owner; status`

