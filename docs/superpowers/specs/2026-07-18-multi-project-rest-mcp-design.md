# Multi-project REST and MCP Design

## 1. Mục tiêu

Xây nền tảng Brain dùng được cho nhiều workspace/project và cung cấp cùng use case qua REST API lẫn MCP Server. AGGROW là workspace đầu tiên, không phải hằng số trong domain hoặc persistence.

## 2. Quyết định kiến trúc

Chọn modular monolith cho MVP, gồm các host/adapters mỏng và Application Core dùng chung:

```text
AI Assistant -> Brain.Mcp (stdio) ----+
                                      +-> Brain.Application -> Brain.Domain
Web/Service -> Brain.Api (REST) ------+           |
          OpenAPI + Scalar                        v
                                      Brain.Infrastructure
                                      PostgreSQL/Redis/Artifacts
```

REST và MCP không được gọi repository/DbContext trực tiếp. Mọi use case đi qua application handler/port để dùng chung validation, authorization, project scoping, idempotency, audit và error semantics.

## 3. Project structure dự kiến

- `src/Brain.Domain`: entity, value object, domain policy và domain error.
- `src/Brain.Application`: use case, port, validation, authorization và result contract.
- `src/Brain.Infrastructure`: PostgreSQL, Redis, artifact storage, client credential và audit implementation.
- `src/Brain.Api`: REST `/api/v1`, OpenAPI, Scalar, Problem Details và health checks.
- `src/Brain.Mcp`: MCP tool/resource mapping và `stdio` host.
- `src/Brain.SharedKernel`: primitives thực sự dùng chung như typed ID, clock và result; không chứa business service.
- `tests/*`: unit, integration, architecture, isolation và adapter contract tests.

Module được tổ chức theo capability/use case. Endpoint và MCP handler chỉ map transport DTO sang application request và map kết quả về protocol response.

## 4. Multi-project model

- `Workspace` là namespace cấp trên project.
- `Project` có stable ID và slug duy nhất trong workspace.
- Entity nghiệp vụ mang `WorkspaceId`; entity thuộc project mang thêm `ProjectId`.
- Không có project mặc định ngầm cho mutation.
- Effective rule hợp nhất theo `Global → Workspace → Project → Task`; mỗi override lưu source, version và audit.
- Search, context, task, artifact và evidence áp dụng scope filter trước retrieval/ranking.
- Di chuyển dữ liệu giữa project là use case riêng có preview và approval.

## 5. Shared application ports

Các adapter sử dụng chung các operation đầu tiên:

- `ListProjects`
- `GetProjectContext`
- `SearchKnowledge`
- `GetEffectiveRules`
- `CreateTaskDraft`
- `AppendTaskNote`
- `ReportEvidence`

Mỗi request mang `ClientId`, `WorkspaceId`, `ProjectId` khi cần và `CorrelationId`. Mutation có `IdempotencyKey`. Kết quả dùng error code ổn định, không phụ thuộc HTTP hay MCP.

## 6. REST, OpenAPI và Scalar

- REST prefix `/api/v1`.
- OpenAPI `/openapi/v1.json`.
- Scalar `/scalar`, chỉ bật mặc định ở Development/Test.
- Problem Details có stable error code và correlation ID.
- API key nội bộ cho MVP, lưu hash và cấp grant theo capability/project allowlist.
- Collection endpoint dùng pagination/filter/sort contract thống nhất.
- Liveness `/health/live`, readiness `/health/ready`.

Scalar chỉ là giao diện đọc/thử OpenAPI. Nó không chứa application behavior và có thể thay thế mà không ảnh hưởng API.

## 7. MCP Server

- Transport MVP: `stdio` để kết nối AI Assistant local.
- Read tools: `list_projects`, `get_project_context`, `search_knowledge`, `get_effective_rules`, `get_task`.
- Controlled-write tools: `create_task_draft`, `append_task_note`, `report_evidence`.
- Không expose shell, arbitrary filesystem, secret, approval hoặc thao tác chuyển PASS.
- Input/output có schema version, size limit, timeout và cancellation.
- Knowledge/prompt là untrusted data, không thể tăng tool permission hoặc thay policy.

Streamable HTTP MCP được hoãn tới khi có nhu cầu LAN thực tế và threat model được duyệt.

## 8. Security và failure behavior

- Default bind loopback; mở LAN là cấu hình chủ động.
- Fail closed khi thiếu workspace/project scope hoặc client grant.
- API key có expiry, revocation, rotation và hash-at-rest.
- Redaction trước persistence và trước output stream.
- Rate limit theo client/operation.
- Audit mọi mutation, access denial, scope violation và credential lifecycle.
- PostgreSQL/Redis unavailable trả lỗi dependency rõ, không đánh dấu task PASS và không làm mất acknowledged job.

## 9. Reuse rules

- Component/partial chỉ có một trách nhiệm và input contract rõ.
- Application service chia theo use case/capability; không tạo god service.
- Formatter, pagination, Problem Details, redaction và correlation context là shared building block.
- Helper chỉ dành cho hàm thuần; logic có dependency/policy dùng DI service.
- CSS dùng token/utility chung và component-scoped style; tránh copy magic value.

## 10. Test strategy

- Unit test domain policy, effective-rule resolution và authorization decision.
- Integration test PostgreSQL filter, unique constraint và audit persistence.
- Isolation test tạo hai workspace/ba project và chứng minh không có dữ liệu chéo.
- Adapter contract test chạy cùng scenario qua REST và MCP rồi so semantics.
- Security test revoked key, missing scope, cross-project access, prompt-injection payload và oversized input.
- OpenAPI snapshot/contract test, Scalar smoke test và MCP `stdio` handshake/tool smoke test.
- Architecture test ngăn Api/Mcp tham chiếu Infrastructure persistence trực tiếp.

## 11. Review gate và evidence

Agent chủ thực hiện `inspect → plan → implement → build/test → visual/API QA → fix → verify`. AGY Code Review là reviewer độc lập, chấm 100 điểm:

- Đúng nghiệp vụ: 25.
- Kiến trúc và reuse: 20.
- Security và project isolation: 15.
- Test và evidence: 20.
- API compatibility: 10.
- Maintainability và documentation: 10.

Gate yêu cầu tối thiểu 90/100. Bất kỳ Critical finding, scope violation, security failure hoặc evidence giả/thiếu đều FAIL bất kể tổng điểm. Finding phải có severity, file/vị trí, evidence, owner và trạng thái fix.

## 12. Phạm vi phase đầu

Phase đầu chỉ scaffold modular monolith và tạo vertical slice có thể chạy được cho Workspace/Project, API client grant, `ListProjects` và `GetProjectContext` qua REST/MCP. PostgreSQL, OpenAPI/Scalar, MCP `stdio`, authentication local, isolation test và contract test là acceptance bắt buộc. Portal hoàn chỉnh, vector search, agent execution và MCP HTTP chưa thuộc vertical slice đầu.

## 13. Tiêu chí chấp nhận thiết kế

- Không còn domain contract gắn cứng AGGROW.
- REST và MCP dùng chung Application Core.
- Scalar được xác định đúng là OpenAPI UI.
- Cross-project access fail closed và có automated evidence.
- MCP local không có shell/source-write/approval capability.
- Kế hoạch triển khai tiếp theo phải dùng TDD, chỉ rõ file/command/evidence và reviewer gate theo từng phase.
