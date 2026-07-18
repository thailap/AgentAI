# BRD — AGGROW Brain Wiki & Agent Orchestration Platform

## 1. Thông tin tài liệu

| Thuộc tính | Giá trị |
| --- | --- |
| Tên sản phẩm | AGGROW Brain Wiki |
| Phiên bản BRD | 1.2 |
| Trạng thái | Đề xuất triển khai |
| Chủ sở hữu dữ liệu | Tổ chức vận hành; AGGROW là workspace mặc định đầu tiên |
| Brain Agent mặc định | Agy (Antigravity CLI) |
| Mô hình giai đoạn đầu | Portal/API/Worker/Agent Runner chạy local; PostgreSQL đặt trên server |
| Mục tiêu dài hạn | Có thể thay Agy bằng Codex, Gemini hoặc model khác mà không mất tri thức |

## 2. Bối cảnh

Quá trình phát triển AGGROW đang sử dụng nhiều AI agent, tài liệu BRD, kế hoạch migration, log build/test, báo cáo QA và screenshot. Kiến thức hiện phân tán trong hội thoại, source code, Markdown và output của các công cụ. Việc phải đọc lại toàn bộ context làm tăng token, thời gian phân tích và nguy cơ agent bỏ sót business rule hoặc lặp lại lỗi cũ.

AGGROW Brain Wiki được xây dựng như một hệ thống độc lập, có khả năng phục vụ nhiều workspace và nhiều project, để lưu trữ tri thức, điều phối agent, tiếp nhận task trực tiếp từ người dùng và quản lý vòng đời thực thi có bằng chứng. AGGROW là workspace mặc định đầu tiên nhưng domain model, API và chính sách không được gắn cứng với AGGROW. Dữ liệu và workflow thuộc quyền kiểm soát của tổ chức vận hành, không phụ thuộc vào một project hoặc nhà cung cấp AI cụ thể.

## 3. Mục tiêu kinh doanh

- Tạo một nguồn tri thức duy nhất cho project, module, route, API, business rule, task và quyết định kỹ thuật.
- Phục vụ nhiều workspace/project với namespace, quyền truy cập, rule, ngân sách và dữ liệu tách biệt.
- Cho phép người dùng tạo, theo dõi, duyệt và trao đổi trong task ngay trên Brain Wiki.
- Dùng Agy làm Brain Agent mặc định trong giai đoạn đầu.
- Cho phép kết nối Codex, Gemini, model local hoặc agent khác qua adapter chuẩn.
- Giảm context lặp, token và thời gian phân tích bằng RAG/KAG và context compression.
- Duy trì quy trình `inspect → plan → implement → build/test → visual QA → fix → verify`.
- Không cho agent tự báo hoàn thành nếu thiếu bằng chứng kiểm tra thực tế.
- Tạo dữ liệu chất lượng cao để sau này fine-tune/LoRA hoặc distill một AGGROW Agent riêng khi điều khoản sử dụng cho phép.

## 4. Nguyên tắc thiết kế

1. Dữ liệu thuộc AGGROW; model chỉ là thành phần có thể thay thế.
2. Chỉ ghi nhận hội thoại được gắn với một Project/Task.
3. Không lưu secret, password, access token hoặc connection string dạng rõ.
4. AI thực hiện không được tự duyệt kết quả cuối của chính nó.
5. Mọi trạng thái PASS phải có evidence từ build/test/QA.
6. Agent chỉ được sửa file trong scope task.
7. Các thay đổi DB, security, deployment hoặc business rule phải có human approval.
8. Ưu tiên task nhỏ, context ngắn và interface rõ để AI rẻ vẫn làm việc ổn định.
9. PostgreSQL là hệ lưu trữ chính; graph database riêng chưa bắt buộc trong MVP.
10. Local Agent Runner không mở quyền thực thi trực tiếp cho server Brain.
11. Mọi truy vấn và mutation nghiệp vụ phải được giới hạn bởi `WorkspaceId` và `ProjectId`; không truy cập chéo project theo giá trị mặc định ngầm định.
12. Rule kế thừa theo thứ tự `Global → Workspace → Project → Task`; override phải có nguồn, version và audit.
13. REST API và MCP chỉ là adapter; business rule phải nằm trong Application Core dùng chung.

## 5. Phạm vi

### 5.1. Trong phạm vi MVP

- Quản lý project, module, route, component, API, business rule và tài liệu.
- Quản lý workspace và cô lập dữ liệu/cấu hình giữa nhiều project.
- Chat theo Project/Task.
- Tạo task bằng form hoặc ngôn ngữ tự nhiên.
- Giao task cho Agy qua Local Agent Runner.
- Theo dõi realtime trạng thái agent, log, build/test và QA evidence.
- Import Markdown và metadata source code từ thư mục được cho phép.
- Hybrid search: full-text, vector và quan hệ knowledge graph.
- Context Compiler tạo context package tối thiểu cho agent.
- Model Router theo loại task, độ khó, rủi ro và ngân sách.
- QA Gate, điểm số, vòng fix tự động và approval gate.
- Lưu screenshot, log và artifact vào local storage có metadata trong PostgreSQL.
- Backup/restore dữ liệu và artifact.
- Docker Compose chạy các service local.
- REST API có OpenAPI/Scalar và MCP Server cho AI Assistant chạy local/LAN.

### 5.2. Ngoài phạm vi MVP

- Fine-tune hoặc distillation model production.
- Cho server Brain điều khiển trực tiếp máy developer không qua Agent Runner.
- Tự động push code, merge PR hoặc deploy production không có approval.
- Thu thập toàn bộ hội thoại cá nhân ngoài Project/Task.
- Graph database riêng như Neo4j.
- Cluster multi-node hoặc high availability.

## 6. Người dùng và vai trò

| Vai trò | Quyền chính |
| --- | --- |
| Owner | Cấu hình hệ thống, project, agent, budget, security và backup |
| Admin | Quản lý project, thành viên, knowledge và workflow |
| Developer | Tạo task, chat, duyệt scope, xem log và evidence |
| Reviewer | Review thay đổi, chấm điểm và mở khóa task tiếp theo |
| Agent | Đọc context được cấp, thực thi tool trong scope và gửi evidence |
| Viewer | Chỉ đọc Wiki, task và báo cáo |

## 7. Kiến trúc triển khai giai đoạn đầu

```text
Máy Developer
├── Vue 3 Brain Portal
├── ASP.NET Core Brain API
├── Background Worker
├── Redis
├── Local Artifact Storage
├── Local Agent Runner
│   ├── Agy Adapter
│   ├── Codex Adapter (tùy môi trường)
│   ├── Gemini Adapter
│   └── Local Model Adapter
└── Source code / Browser / Build tools
             │ TLS + allowlist
             ▼
PostgreSQL Server
├── Brain metadata
├── Knowledge records
├── Conversation/task history
├── Full-text index
└── pgvector embeddings
```

### 7.1. Thành phần

| Thành phần | Trách nhiệm |
| --- | --- |
| Brain Portal | Chat, Wiki, task board, route matrix, QA và monitoring |
| Brain API | Authentication, authorization, project/task/knowledge API |
| MCP Server | Cung cấp resource/tool có kiểm soát cho AI Assistant qua cùng Application Core |
| Worker | Import, chunking, embedding, summary, indexing và cleanup |
| Redis | Queue, cache, distributed lock và realtime state |
| Agent Runner | Nhận job được ký, chạy agent local trong scope và trả evidence |
| Context Orchestrator | Kết hợp RAG, KAG, code graph và policy để tạo context |
| Model Router | Chọn model/agent theo capability, risk và budget |
| QA Engine | Chạy checklist, tính điểm, tạo vòng fix hoặc yêu cầu review |
| Artifact Storage | Lưu screenshot, log, patch, report và file đính kèm |

## 8. Chức năng nghiệp vụ

### 8.1. Project Brain

- Tạo Workspace để nhóm các project, thành viên, rule, quota và client tích hợp.
- Tạo project và khai báo root/source repository.
- Cấu hình thư mục được phép đọc, ghi và bỏ qua.
- Khai báo stack, database, conventions, AGENTS/rules và Definition of Done.
- Theo dõi module, route, owner, trạng thái conversion và mức độ coverage.
- Mỗi project có namespace ổn định, không phụ thuộc tên hiển thị và không trùng trong một workspace.
- Cấu hình/rule có hiệu lực được hợp nhất theo `Global → Workspace → Project → Task` và hiển thị rõ nguồn override.

### 8.1.1. Cô lập workspace/project

- Mọi entity thuộc nghiệp vụ phải mang `WorkspaceId`; entity cấp project phải mang thêm `ProjectId`.
- API không suy luận project từ project mặc định khi thực hiện mutation.
- Search, context compilation, artifact và audit phải áp dụng project filter trước khi ranking hoặc trả kết quả.
- Client/agent chỉ thấy workspace/project nằm trong allowlist quyền của nó.
- Di chuyển dữ liệu giữa project là thao tác riêng, có preview, human approval và audit; không hỗ trợ ngầm trong CRUD thông thường.

### 8.2. Wiki & Knowledge

- Soạn Markdown UTF-8 có version history.
- Liên kết tài liệu với project, module, route, API, task và decision.
- Import có kiểm soát từ `docs/`, source metadata, Git diff và test report.
- Đánh dấu tài liệu: draft, approved, superseded hoặc archived.
- Hiển thị nguồn, phiên bản, thời điểm cập nhật và độ tin cậy.

### 8.3. Chat Workspace

- Mỗi hội thoại bắt buộc thuộc Project hoặc Task.
- Tin nhắn hỗ trợ text, file, screenshot, code reference và command.
- Tự động lọc secret trước khi lưu.
- Cuối mỗi phiên tạo summary, decisions, actions và unresolved issues.
- Người dùng có thể chỉnh hoặc loại bỏ summary trước khi đưa vào knowledge chính thức.

### 8.4. Task Command Center

- Tạo task bằng form hoặc mô tả tự nhiên.
- Bắt buộc có scope, acceptance criteria, files/routes dự kiến và risk level.
- Hiển thị trạng thái `pending`, `planning`, `running`, `review`, `fixing`, `passed`, `failed`, `blocked`, `cancelled`.
- Người dùng có thể pause, resume, retry, reassign hoặc yêu cầu approval.
- Task tiếp theo chỉ được unlock khi task hiện tại đạt gate đã cấu hình.

### 8.5. Agent Registry & Runtime

- Đăng ký Agy, Codex, Gemini và local model theo adapter.
- Lưu capability: coding, review, vision, documentation, debugging và architecture.
- Theo dõi success rate, average score, retry count, token và estimated cost.
- Agent nhận context package và permission manifest, không nhận toàn bộ project mặc định.
- Agent Runner sử dụng job lease, heartbeat, timeout và cancellation.

### 8.6. Live Execution Monitor

- Hiển thị agent đang chạy, bước hiện tại, heartbeat và thời gian đã dùng.
- Stream log đã redaction; không hiển thị credential.
- Hiển thị file thay đổi, command đã chạy và kết quả từng check.
- Cảnh báo khi agent im lặng, timeout, scope violation hoặc build failure.

### 8.7. QA & Approval

- Checklist theo loại task: API, UI, database, security, documentation.
- UI task bắt buộc có visual QA trên route thật và breakpoint được cấu hình.
- Lưu điểm Agent Reviewer và điểm Final Reviewer độc lập.
- Điểm dưới ngưỡng tạo Fix Cycle cho đúng task, không mở task kế tiếp.
- SweetAlert/modal/button/business flow phải được kiểm tra theo inventory nếu task liên quan UI migration.

## 9. RAG, KAG và Context Orchestration

### 9.1. Hybrid retrieval

Context Orchestrator kết hợp:

- PostgreSQL full-text search cho tên route, symbol, barcode, mã lỗi và thuật ngữ chính xác.
- `pgvector` cho tìm kiếm ngữ nghĩa trên BRD, hội thoại, decision và lỗi cũ.
- Knowledge Graph metadata cho quan hệ nghiệp vụ.
- GitNexus hoặc code graph adapter cho symbol, caller, callee, process và blast radius.
- Temporal ranking để ưu tiên tài liệu mới, code hiện tại và decision chưa bị thay thế.

### 9.2. Knowledge graph tối thiểu

```text
Project → Module → Route → Component → API → Business Rule
                         ↘ Task → Change → Test → Evidence
Decision → supersedes → Decision
Bug → caused_by → Rule/Change
Agent → executed → Task
```

MVP lưu node/edge trong PostgreSQL. Chỉ chuyển sang graph database riêng khi số quan hệ, độ sâu truy vấn hoặc tải thực tế chứng minh cần thiết.

### 9.3. Context package

Mỗi job gửi cho agent tối đa các nhóm sau:

1. Objective và acceptance criteria.
2. Scope/permission manifest.
3. Business rules liên quan.
4. File/symbol/API liên quan.
5. Quyết định mới nhất.
6. Lỗi tương tự và cách sửa đã được xác minh.
7. Test/QA checklist.
8. Budget, timeout và output contract.

## 10. Điều phối model và tối ưu chi phí

### 10.1. Routing policy

| Loại việc | Mặc định |
| --- | --- |
| Import, indexing, summary, inventory | Script hoặc model local/rẻ |
| CRUD, component nhỏ, test cơ bản | Agy/model rẻ |
| Build, lint, screenshot | Tool tự động |
| Debug khó, kiến trúc, security, business rule mới | Model mạnh |
| Final review rủi ro cao | Model mạnh hoặc human reviewer |

### 10.2. Fallback

1. Agent rẻ thực hiện.
2. Tool chạy build/test/QA.
3. Reviewer độc lập chấm.
4. Nếu fail, agent sửa trong số vòng giới hạn.
5. Nếu không hội tụ, Model Router escalates lên model mạnh.
6. Nếu chạm risk gate, dừng để chờ human approval.

### 10.3. Budget

- Giới hạn theo project, task, ngày và agent.
- Cảnh báo ở 70%, 90% và 100% ngân sách.
- Cache embedding và context summary theo content hash.
- Không gửi lại file không đổi.
- Báo cáo token/cost estimate theo task và tỷ lệ pass.

## 11. Learning Pipeline

Hệ thống không sao chép trọng số hoặc chain-of-thought ẩn của model. Hệ thống chỉ lưu dữ liệu được phép:

- Requirement, context đã cấp và output công khai.
- Decision trace có cấu trúc.
- Tool actions, patch, build/test và evidence.
- Review feedback, điểm số và kết quả cuối.

Chỉ task đã được duyệt, không chứa secret và đạt quality gate mới được đưa vào Dataset Registry. Dataset có version, license/source, consent, redaction status và evaluation score. Fine-tune/LoRA hoặc distillation là phase sau và phải qua compliance review.

## 12. Dữ liệu cốt lõi

| Entity | Nội dung |
| --- | --- |
| Workspace | Namespace cấp cao, thành viên, rule, quota và project |
| Project | Cấu hình, repository, rules, budget |
| ApiClient/ClientGrant | Danh tính client, credential hash, scope và project allowlist |
| Module/Route | Inventory chức năng và liên kết code |
| KnowledgeDocument | Markdown, source, version, status |
| KnowledgeChunk | Chunk, embedding, metadata |
| KnowledgeNode/Edge | Quan hệ KAG |
| Conversation/Message | Hội thoại theo Project/Task |
| Task/TaskCycle | Yêu cầu và từng vòng implement/fix |
| Agent/Capability | Adapter, năng lực và thống kê |
| Execution/ToolCall | Lần chạy và hành động |
| Artifact | Screenshot, log, patch, report |
| TestRun/QaResult | Bằng chứng và điểm số |
| Decision | Quyết định, lý do và quan hệ supersede |
| DatasetSample | Dữ liệu đã duyệt cho learning pipeline |
| AuditEvent | Ai làm gì, khi nào, trên đối tượng nào |

## 13. API và tích hợp

Brain API phải có OpenAPI và version `/api/v1`.

REST API, MCP Server và các adapter agent dùng chung Application Core. Adapter không được truy cập trực tiếp DbContext/repository để bỏ qua authorization, validation, audit hoặc scope policy.

Nhóm API tối thiểu:

- `/workspaces`, `/api-clients`, `/client-grants`
- `/projects`, `/modules`, `/routes`
- `/knowledge`, `/search`, `/graph`
- `/conversations`, `/messages`
- `/tasks`, `/task-cycles`, `/approvals`
- `/agents`, `/agent-runners`, `/executions`
- `/artifacts`, `/test-runs`, `/qa-results`
- `/decisions`, `/datasets`, `/budgets`
- `/events` cho Server-Sent Events hoặc WebSocket

### 13.1. REST, OpenAPI và Scalar

- REST API dùng prefix `/api/v1`; breaking change phải tạo API version mới.
- OpenAPI document được xuất tại `/openapi/v1.json`; contract phải có operation ID ổn định, schema rõ, response lỗi chuẩn và security scheme.
- Scalar chỉ là UI đọc/thử OpenAPI tại `/scalar`, không chứa business logic và không thay thế REST API.
- Scalar và OpenAPI runtime endpoint mặc định chỉ bật ở Development/Test. Nếu bật trong LAN phải có authentication và cấu hình rõ.
- Mutation hỗ trợ `Idempotency-Key` cho create task, start execution, approval và report evidence.
- Response lỗi dùng Problem Details, có `correlationId`, mã lỗi ổn định và không lộ exception/secret.
- Collection API dùng pagination/filter/sort thống nhất; giới hạn page size do cấu hình server kiểm soát.
- Có `/health/live` và `/health/ready`; readiness kiểm tra dependency bắt buộc nhưng không trả secret.

### 13.2. MCP Server cho AI Assistant

- MVP hỗ trợ MCP qua `stdio` trên máy local. Transport HTTP chỉ triển khai ở phase sau khi có yêu cầu LAN thực tế và threat model được duyệt.
- MCP tool/resource gọi cùng Application Core với REST API và phải truyền client identity, workspace, project và correlation ID.
- Tool đọc MVP: `list_projects`, `get_project_context`, `search_knowledge`, `get_task`, `get_effective_rules`.
- Tool ghi có kiểm soát: `create_task_draft`, `append_task_note`, `report_evidence`; không tự approve hoặc chuyển task thành PASS.
- Không expose shell command, filesystem tùy ý, secret, raw connection string hoặc tool sửa source trực tiếp qua MCP.
- Mỗi tool có input/output schema versioned, giới hạn kích thước, timeout, cancellation và audit.
- Prompt/resource chỉ là dữ liệu hỗ trợ; không được phép ghi đè system policy, permission manifest hoặc approval gate.

### 13.3. Client compatibility và giới hạn sử dụng

- `ApiClient` đại diện Portal, Runner, MCP host hoặc integration khác; secret chỉ lưu dạng hash và hiển thị một lần khi cấp.
- Grant dùng least privilege theo capability và workspace/project allowlist.
- Local test dùng API key; kiến trúc authentication phải cho phép thay bằng OIDC mà không đổi Application Core.
- Rate limit áp dụng theo client và operation; trả `429` cùng thời gian retry.
- Contract test bảo đảm REST và MCP trả cùng semantics cho use case dùng chung.

Adapter contract tối thiểu:

- `GetCapabilities`
- `StartExecution`
- `StreamEvents`
- `CancelExecution`
- `CollectArtifacts`
- `ReportHeartbeat`

Application port tối thiểu cho adapter AI Assistant:

- `ListProjects`
- `GetProjectContext`
- `SearchKnowledge`
- `GetEffectiveRules`
- `CreateTaskDraft`
- `AppendTaskNote`
- `ReportEvidence`

## 14. Bảo mật

- Kết nối PostgreSQL server bắt buộc TLS nếu đi qua mạng ngoài localhost/LAN tin cậy.
- Database user của Brain dùng least privilege và schema riêng.
- Connection string lưu bằng user secret, environment secret hoặc secret manager.
- Redaction trước khi persistence và trước khi stream log.
- Scope manifest định nghĩa path, command và network policy được phép.
- Agent Runner chỉ pull job đã xác thực hoặc nhận job qua channel có chữ ký.
- AGY Coordinator được phép fan-out nhiều AGY sub-agent có scope, file ownership và dependency graph riêng; chỉ fan-out task độc lập, không cho hai agent ghi cùng file.
- AGY Coordinator phải fan-in, kiểm tra conflict và chạy verification hợp nhất; report của sub-agent chỉ là input, không phải PASS.
- Không cho Portal gửi shell command tùy ý trực tiếp đến máy developer.
- Audit event append-only cho thay đổi quyền, approval, task và dataset.
- Artifact có checksum, content type allowlist và giới hạn dung lượng.
- API key chỉ lưu hash, có expiry/revocation/rotation và project allowlist.
- Mặc định bind service vào loopback; mở LAN phải cấu hình host allowlist, TLS hoặc reverse proxy tin cậy và firewall rule.
- Chống prompt injection bằng cách phân biệt instruction tin cậy với knowledge không tin cậy; knowledge không được nâng quyền tool.
- Mọi query phải fail-closed nếu thiếu workspace/project scope hoặc client grant.

## 15. Phi chức năng

- UI responsive ở 375px, 768px, 1024px và 1440px.
- Task/event cập nhật lên Portal không quá 3 giây trong điều kiện bình thường.
- Search trả kết quả trang đầu dưới 2 giây với dữ liệu MVP.
- Không mất task đã xác nhận khi Worker hoặc Agent Runner restart.
- Job có idempotency key và retry an toàn.
- Toàn bộ thời gian hiển thị theo múi giờ Việt Nam; lưu database bằng UTC.
- Format ngày, giờ, số, rate dùng utility/global formatter chung.
- Source code strict typing; interface/type tách khỏi function triển khai.
- Log có `correlationId`, `projectId`, `taskId`, `executionId`.
- API/MCP contract tương thích ngược trong cùng major version và có contract test.
- Shared formatter, pagination, Problem Details, redaction và correlation context phải được tái sử dụng; không sao chép giữa module.
- Endpoint/MCP adapter mỏng; validation, authorization, idempotency và business rule nằm trong Application Core hoặc policy/service chuyên trách.

## 16. Backup và khôi phục

- PostgreSQL backup hằng ngày, giữ tối thiểu 14 phiên bản trong MVP.
- Artifact backup theo incremental hoặc snapshot.
- Mỗi backup có checksum và báo cáo kết quả.
- Kiểm thử restore tối thiểu mỗi tháng.
- Export project thành gói Markdown + JSON + artifact manifest để tránh vendor lock-in.

## 17. Luồng nghiệp vụ chính

### 17.1. Tạo và thực thi task

1. Người dùng chọn Project và tạo Task.
2. Brain phân loại intent, risk và yêu cầu còn thiếu.
3. Context Orchestrator lấy RAG/KAG/code graph context.
4. Người dùng duyệt scope nếu task có quyền ghi.
5. Model Router chọn agent.
6. Local Agent Runner thực thi và stream event.
7. Tool chạy build/test/visual QA.
8. Reviewer độc lập đánh giá.
9. Nếu dưới gate, tạo Fix Cycle và giữ lock.
10. Nếu đạt gate, đóng task, cập nhật knowledge và unlock task kế tiếp.

### 17.2. Ghi nhận hội thoại

1. Người dùng mở Project/Task chat.
2. Mọi message được redaction và ghi audit.
3. Cuối phiên Worker tạo summary, decisions và action items.
4. Người dùng hoặc policy duyệt nội dung được promote vào knowledge.
5. Embedding/index/graph được cập nhật bất đồng bộ.

### 17.3. Học từ task hoàn thành

1. Task đạt gate và có evidence đầy đủ.
2. Worker tạo candidate dataset sample.
3. Redaction, license và quality check chạy tự động.
4. Reviewer duyệt sample.
5. Sample được version hóa trong Dataset Registry.

## 18. Giao diện chính

| Màn hình | Chức năng |
| --- | --- |
| Dashboard | Project health, active agents, cost, quality và blocker |
| Project Brain | Cây module/route/API/rule/document |
| Task Command Center | Board, queue, lock, cycle và approval |
| Task Workspace | Chat, context, files, log, test, screenshot và score |
| Agent Center | Registry, capabilities, heartbeat, cost và success rate |
| Knowledge Explorer | Full-text/vector/graph search và source trace |
| QA Center | Checklist, screenshot comparison và reviewer gate |
| Budget Center | Token, cost, quota và fallback history |
| Dataset Registry | Samples, quality, consent, version và export |
| Settings | Database, storage, runner, security và backup |

## 19. Acceptance Criteria MVP

- [ ] Có thể chạy Portal/API/Worker/Redis/Agent Runner trên máy developer bằng Docker Compose hoặc cấu hình local được tài liệu hóa.
- [ ] Kết nối thành công PostgreSQL server bằng schema và user riêng.
- [ ] Có thể tạo Project, chat và Task trên Portal.
- [ ] Có thể tạo ít nhất hai workspace và ba project mà search/context/task không rò dữ liệu chéo.
- [ ] Chỉ hội thoại gắn Project/Task được lưu.
- [ ] Secret mẫu trong prompt/log bị redaction trước khi persistence.
- [ ] Agy nhận task qua Local Agent Runner và heartbeat hiển thị trên Portal.
- [ ] Scope violation bị từ chối và ghi audit.
- [ ] Task lưu được log, patch, build/test result và screenshot.
- [ ] Hybrid search trả về kết quả có nguồn và phiên bản.
- [ ] Context package không chứa file ngoài scope.
- [ ] Task fail tự tạo Fix Cycle và không unlock task kế tiếp.
- [ ] Task chỉ PASS khi reviewer độc lập đạt ngưỡng và evidence đầy đủ.
- [ ] Có budget limit và fallback policy.
- [ ] Backup và restore thử nghiệm thành công.
- [ ] Export được project knowledge mà không phụ thuộc Agy hoặc model cụ thể.
- [ ] Build, automated tests, lint/typecheck và browser smoke test đều PASS.
- [ ] REST `/api/v1`, OpenAPI và Scalar hoạt động trong Development/Test.
- [ ] MCP `stdio` kết nối được từ một AI Assistant test và chỉ thấy project được cấp quyền.
- [ ] REST và MCP contract test cho các use case dùng chung đều PASS.
- [ ] API key bị revoke hoặc vượt project allowlist bị từ chối và ghi audit.

## 20. Chỉ số thành công

- Giảm ít nhất 25% context lặp trên nhóm task đã có knowledge đầy đủ.
- Giảm ít nhất 20% thời gian từ lúc tạo task đến khi agent bắt đầu implement.
- Tỷ lệ task cơ học được xử lý bằng model rẻ đạt tối thiểu 70% sau giai đoạn ổn định.
- 100% task PASS có evidence và audit trail.
- 100% task ghi code có scope manifest.
- Không có secret dạng rõ trong database hoặc artifact đã index.
- Knowledge search có citation/source cho mọi kết quả được dùng trong context.

## 21. Lộ trình triển khai

### Phase 1 — Foundation

- Solution structure, Docker Compose local, Brain API, PostgreSQL schema, Redis và authentication.
- Workspace/Project/Task/Conversation/Audit nền tảng, policy inheritance và project isolation.

### Phase 1A — Shared Integration Contract

- Application Core ports dùng chung, REST `/api/v1`, OpenAPI, Scalar và Problem Details.
- MCP `stdio`, ApiClient/grant, project allowlist, idempotency và REST/MCP contract test.

### Phase 2 — Knowledge & Search

- Markdown import, full-text, pgvector, source trace và Knowledge Explorer.

### Phase 3 — Agy Agent Runner

- Runner registration, signed job, heartbeat, event streaming, cancellation và artifacts.

### Phase 4 — Orchestration & QA

- Context Compiler, Model Router, budget, checklist, score gate và Fix Cycle.

### Phase 5 — KAG & Code Intelligence

- Knowledge graph metadata, GitNexus adapter, impact evidence và temporal ranking.

### Phase 6 — Learning & Hardening

- Dataset Registry, evaluation suite, backup/restore drill, monitoring và security review.

Mỗi phase phải có BRD/task riêng, build/test, browser QA, checklist và điểm nghiệm thu tối thiểu 90 trước khi mở phase tiếp theo.

## 22. Rủi ro và xử lý

| Rủi ro | Xử lý |
| --- | --- |
| AI rẻ sinh code kém | Task nhỏ, context chuẩn, test gate, reviewer và fallback |
| RAG trả tài liệu cũ | Version/status/temporal ranking và source citation |
| Agent sửa ngoài scope | Permission manifest, sandbox/worktree và audit |
| Lộ secret qua log | Redaction hai lớp và secret scanner |
| PostgreSQL server mất kết nối | Queue bền vững, retry có backoff và local health warning |
| Brain phụ thuộc Agy | Adapter contract và export chuẩn |
| Rò dữ liệu giữa project | Workspace/project scope bắt buộc, query filter fail-closed và isolation test |
| MCP bị prompt injection hoặc lạm quyền | Tool allowlist, schema validation, trusted instruction boundary và audit |
| REST và MCP lệch business rule | Dùng chung Application Core và contract test chéo adapter |
| Dữ liệu học chất lượng thấp | Chỉ lấy task PASS, reviewer duyệt và dataset versioning |
| Chi phí model tăng | Budget policy, cache, model router và local model |

## 23. Definition of Done

Một task triển khai Brain Wiki chỉ hoàn thành khi:

- Implementation đúng scope và acceptance criteria.
- Affected projects build thành công.
- Unit/integration tests liên quan PASS.
- Lint/typecheck không có lỗi.
- UI được kiểm tra trong browser thật ở route và breakpoint liên quan.
- Security/scope/audit checks PASS.
- Evidence được đính kèm vào Task Workspace.
- Reviewer độc lập chấm đạt ngưỡng.
- Codex là Orchestrator/Task Owner và authoritative reviewer: nhận yêu cầu, phân tích, lập plan, tạo task, review, chấm điểm và quyết định PASS/FAIL.
- AGY là Implementer: nhận task có scope rõ, viết code/test, chạy verification, tự chấm `AgySelfScore` và gửi report về Codex. AGY self-score không phải bằng chứng PASS.
- Codex chạy/đối chiếu verification độc lập và chấm `CodexScore` theo thang 100. Chỉ `CodexScore >=90`, không còn objection/Critical finding và evidence đầy đủ mới PASS.
- Nếu dưới 90 hoặc có yêu cầu sửa, Codex trả task về AGY ở trạng thái `fixing`; AGY phải làm lại và báo cáo vòng mới. Codex chỉ mở task tiếp theo sau khi task hiện tại PASS.
- Nếu blocker cần credential/quyết định, chuyển `Blocked` cho human owner, không tự đóng hoặc bỏ qua task.
- Không còn blocker hoặc issue bắt buộc trong phạm vi task.

### 23.1. Quy tắc tái sử dụng và phân chia trách nhiệm

- Partial view/component chỉ tách khi có một trách nhiệm rõ, contract đầu vào rõ và được dùng lại hoặc làm giảm đáng kể độ phức tạp màn hình.
- Service chia theo use case/domain capability; không tạo service tổng hợp chứa CRUD không liên quan.
- CSS dùng design token và utility chung; style riêng phải scoped theo component/module, không lặp magic value.
- Utility/helper phải thuần, có tên thể hiện nghiệp vụ hoặc hạ tầng rõ; logic cần dependency hoặc policy phải là service có DI, không đặt trong static helper.
- Agent chủ chịu trách nhiệm inspect, plan, implement, build/test, visual QA, fix và tập hợp evidence.
- AGY Code Review độc lập kiểm tra scope, kiến trúc, reuse, security, test, API contract, UI/visual QA và evidence; không tự review code do chính reviewer tạo.
- Thang điểm: đúng nghiệp vụ 25, kiến trúc/reuse 20, security/isolation 15, test/evidence 20, API/compatibility 10, maintainability/documentation 10.
- Checklist và score report phải ghi finding theo mức `Critical`, `Important`, `Minor`, file/vị trí, bằng chứng và trạng thái xử lý.

### 23.2. Multi-agent và Galaxy UI/UX

- Codex là Orchestrator; AGY Coordinator phân rã task và điều phối các AGY sub-agent. Sub-agent phải có `AgentId`, `ParentTaskId`, `ScopeManifest`, `OwnedFiles`, `ForbiddenFiles`, `Branch/Worktree` và evidence riêng.
- Fan-out chỉ được phép khi dependency và file ownership không giao nhau. Shared contract, migration và shared design token có một owner duy nhất hoặc phải chạy tuần tự.
- UI/UX phải qua design brief và review trước implementation; ưu tiên Hallmark, Design Taste và browser visual QA. Thiếu skill bao phủ mới được cài thêm skill.
- Galaxy là design direction: deep-space layered background, cyan/violet/magenta accent có WCAG AA, typography dễ đọc, glow tiết chế, reduced-motion fallback, keyboard/focus state và không để decoration che business data.
- Các màn hình phải biểu đạt active agent, task orbit/pipeline, blocker, review score, evidence và project scope bằng text/icon/state rõ ràng, không phụ thuộc màu đơn thuần.
