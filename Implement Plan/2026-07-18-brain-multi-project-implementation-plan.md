# AGGROW Brain Multi-project REST + MCP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Xây vertical slice Brain có multi-workspace/project isolation, REST `/api/v1`, OpenAPI + Scalar và MCP `stdio` dùng chung Application Core để mọi AI Assistant có thể sử dụng nội bộ.

**Architecture:** Modular monolith với `Brain.Domain`, `Brain.Application`, `Brain.Infrastructure`, `Brain.Api`, `Brain.Mcp` và `Brain.SharedKernel`. REST và MCP chỉ map transport vào cùng application ports; authorization, validation, idempotency, audit và scope policy không được lặp ở adapter.

**Tech Stack:** .NET 10 LTS, ASP.NET Core Minimal API, PostgreSQL, Entity Framework Core/Npgsql, Redis, `Microsoft.AspNetCore.OpenApi`, `Scalar.AspNetCore`, MCP C# SDK, xUnit, WebApplicationFactory, Testcontainers, Docker Compose.

**Execution Model:** Codex điều phối AGY Coordinator. AGY Coordinator được phép fan-out nhiều AGY sub-agent cho các task độc lập; mỗi sub-agent có scope/file ownership/evidence riêng. Coordinator chịu trách nhiệm hợp nhất, giải quyết conflict, chạy verification và gửi một report duy nhất cho Codex.

## Global Constraints

- AGGROW chỉ là workspace đầu tiên; domain không hard-code tên AGGROW.
- Mọi entity nghiệp vụ có `WorkspaceId`; entity cấp project có thêm `ProjectId`.
- Rule kế thừa theo `Global → Workspace → Project → Task`.
- REST và MCP dùng chung Application Core; adapter không gọi DbContext/repository trực tiếp.
- MCP MVP dùng `stdio`; không expose shell, arbitrary filesystem, secret, approval hoặc chuyển task thành PASS.
- Mặc định bind loopback; chỉ mở LAN bằng cấu hình chủ động.
- API key chỉ lưu hash, có expiry/revoke/rotation và project allowlist.
- Mọi mutation phải có audit và hỗ trợ `Idempotency-Key` ở các operation đã quy định.
- Shared formatter, pagination, Problem Details, redaction và correlation context phải tái sử dụng.
- Codex là Orchestrator/Task Owner: nhận yêu cầu, phân tích, lập plan, tạo task, review và quyết định PASS/FAIL. AGY là Implementer: nhận task có scope rõ, viết code/test, chạy verification, tự chấm sơ bộ và gửi report về Codex.
- Điểm AGY chỉ là self-score tham khảo. Codex phải review độc lập trên diff và evidence, chấm theo thang Codex 100 điểm. Chỉ `CodexScore >= 90`, không còn objection và evidence độc lập PASS mới được PASS task.
- Nếu CodexScore < 90 hoặc còn finding/objection, Codex trả task về AGY với danh sách yêu cầu sửa; AGY phải implement lại và gửi report mới. Codex lặp vòng này cho đến khi PASS hoặc blocker thật sự cần human decision.
- Codex chỉ tạo task tiếp theo sau khi task hiện tại PASS; không được bỏ qua task FAIL để tiếp tục chuỗi phụ thuộc.
- AGY sub-agent chỉ được chạy song song khi không có dependency hoặc shared-file conflict; task phụ thuộc phải chờ upstream PASS.
- Mỗi sub-agent phải có `AgentId`, `ParentTaskId`, `ScopeManifest`, `OwnedFiles`, `Branch/Worktree`, `Commands`, `Evidence` và `Status`.
- Không cho hai sub-agent ghi cùng một file; shared contract/schema phải có một owner duy nhất hoặc được serialize qua Coordinator.
- Coordinator không được tin report của sub-agent nếu chưa kiểm tra diff và chạy verification hợp nhất.
- Khi một sub-agent fail, Coordinator chỉ retry task đó hoặc reassign; không reset/xóa thay đổi của sub-agent khác.
- Sub-agent UI/UX phải dùng Design Taste + Hallmark; sub-agent API/quality dùng Superpowers + TDD; visual QA dùng Browser/Playwright.
- Không thay đổi database, security, deployment hoặc business rule ngoài task nếu chưa có approval.

---

## Phase 0 — Baseline và governance

### Task 0.1: Khởi tạo solution và quality gates

**Files:**
- Create: `global.json`
- Create: `Directory.Build.props`
- Create: `Directory.Packages.props`
- Create: `Brain.slnx`
- Create: `src/Brain.SharedKernel/Brain.SharedKernel.csproj`
- Create: `src/Brain.Domain/Brain.Domain.csproj`
- Create: `src/Brain.Application/Brain.Application.csproj`
- Create: `src/Brain.Infrastructure/Brain.Infrastructure.csproj`
- Create: `src/Brain.Api/Brain.Api.csproj`
- Create: `src/Brain.Mcp/Brain.Mcp.csproj`
- Create: `tests/Brain.UnitTests/Brain.UnitTests.csproj`
- Create: `tests/Brain.IntegrationTests/Brain.IntegrationTests.csproj`
- Create: `tests/Brain.ContractTests/Brain.ContractTests.csproj`
- Create: `.editorconfig`
- Create: `README.md`

**Interfaces:** Produces project references and test commands consumed by every later task.

- [ ] **Step 1: Write the failing architecture test** in `tests/Brain.UnitTests/Architecture/ProjectDependencyTests.cs` asserting `Brain.Api` and `Brain.Mcp` do not reference `Brain.Infrastructure` directly.
- [ ] **Step 2: Run** `dotnet test tests/Brain.UnitTests/Brain.UnitTests.csproj --filter FullyQualifiedName~ProjectDependencyTests`; expected initial FAIL because projects do not exist.
- [ ] **Step 3: Create the solution/projects** with target framework `net10.0`, nullable enabled, implicit usings enabled and warnings treated as errors.
- [ ] **Step 4: Implement the architecture test** using NetArchTest or `Microsoft.CodeAnalysis` project-reference inspection; domain may reference only SharedKernel, Application may reference Domain/SharedKernel, Infrastructure may reference Application/Domain, Api/Mcp may reference Application/SharedKernel.
- [ ] **Step 5: Run** `dotnet restore` then the filtered test; expected PASS.
- [ ] **Step 6: Run** `dotnet build Brain.slnx --configuration Release`; expected exit code 0 and no warnings.

### Task 0.2: Tạo checklist và review template

**Files:**
- Create: `Implement Plan/AGY-Code-Review-Checklist.md`
- Create: `Implement Plan/QA-Evidence-Index.md`

- [ ] **Step 1:** Ghi scorecard 100 điểm: nghiệp vụ 25, kiến trúc/reuse 20, security/isolation 15, test/evidence 20, API compatibility 10, maintainability/docs 10.
- [ ] **Step 2:** Ghi mandatory checks: build, unit, integration, contract, isolation, secret scan, OpenAPI, Scalar, MCP handshake, browser/API smoke.
- [ ] **Step 3:** Ghi finding format gồm severity, file/line, evidence, owner, due phase, status.
- [ ] **Step 4:** Ghi evidence naming `evidence/<phase>/<task>/<timestamp>-<check>.json|txt|png` và rule không claim PASS nếu thiếu output command.

### Task 0.3: AGY multi-agent orchestration policy

**Files:**
- Create: `Implement Plan/AGY-Multi-Agent-Policy.md`
- Create: `Implement Plan/AGY-Agent-Task-Template.md`
- Create: `Implement Plan/AGY-Agent-Dependency-Graph.md`

- [ ] **Step 1:** Định nghĩa role `AGY-Coordinator`, `AGY-Implementer`, `AGY-UIUX`, `AGY-TestQA`, `AGY-Docs` và quyền của từng role.
- [ ] **Step 2:** Định nghĩa fan-out rule: chỉ tách task độc lập; mỗi agent có owned files, forbidden files, acceptance criteria và timeout.
- [ ] **Step 3:** Định nghĩa fan-in rule: Coordinator kiểm tra conflict, chạy full verification và tạo merged report; report con không được coi là PASS.
- [ ] **Step 4:** Định nghĩa retry/reassign và trạng thái `queued`, `running`, `self_review`, `blocked`, `merged`, `rejected`.
- [ ] **Step 5:** Viết ví dụ dependency graph cho một task API + UI + test chạy song song; chạy policy lint để không có duplicate ownership.

## Phase 1 — Core domain, workspace/project isolation và API client

### Task 1.1: Domain identifiers và workspace/project model

**Files:**
- Create: `src/Brain.SharedKernel/Ids/WorkspaceId.cs`
- Create: `src/Brain.SharedKernel/Ids/ProjectId.cs`
- Create: `src/Brain.SharedKernel/Ids/ClientId.cs`
- Create: `src/Brain.Domain/Workspaces/Workspace.cs`
- Create: `src/Brain.Domain/Projects/Project.cs`
- Test: `tests/Brain.UnitTests/Domain/WorkspaceProjectTests.cs`

**Interfaces:** `Workspace.Create(WorkspaceId,string,string)`, `Project.Create(ProjectId,WorkspaceId,string,string)`; slug unique within workspace; empty names/slugs rejected.

- [ ] **Step 1:** Write tests for valid creation, blank name rejection, slug normalization and project from another workspace not being implicitly attachable.
- [ ] **Step 2:** Run filtered xUnit tests; expected FAIL with missing types.
- [ ] **Step 3:** Implement immutable typed IDs and domain factories with explicit `WorkspaceId` input.
- [ ] **Step 4:** Run filtered tests; expected PASS.
- [ ] **Step 5:** Run all unit tests and commit `feat(domain): add workspace and project isolation model`.

### Task 1.2: Effective rule inheritance

**Files:**
- Create: `src/Brain.Domain/Policies/RuleLayer.cs`
- Create: `src/Brain.Domain/Policies/RuleOverride.cs`
- Create: `src/Brain.Application/Policies/IEffectiveRuleResolver.cs`
- Create: `src/Brain.Application/Policies/EffectiveRuleResolver.cs`
- Test: `tests/Brain.UnitTests/Policies/EffectiveRuleResolverTests.cs`

**Interfaces:** `Task<EffectiveRules> ResolveAsync(WorkspaceId,ProjectId,TaskId?,CancellationToken)`; precedence is Global, Workspace, Project, Task and every override retains source/version.

- [ ] **Step 1:** Write tests proving project overrides workspace, task overrides project, unrelated workspace/project rules are ignored and missing scope fails closed.
- [ ] **Step 2:** Run filtered tests; expected FAIL.
- [ ] **Step 3:** Implement resolver against `IRuleSource` with deterministic precedence and audit metadata.
- [ ] **Step 4:** Run filtered and full unit tests; expected PASS.
- [ ] **Step 5:** Commit `feat(policy): resolve effective rules by scope`.

### Task 1.3: API client grants and authorization context

**Files:**
- Create: `src/Brain.Application/Auth/AuthorizationContext.cs`
- Create: `src/Brain.Application/Auth/IClientGrantService.cs`
- Create: `src/Brain.Infrastructure/Auth/ApiKeyHasher.cs`
- Create: `src/Brain.Infrastructure/Auth/ClientGrantService.cs`
- Test: `tests/Brain.UnitTests/Auth/GrantPolicyTests.cs`

**Interfaces:** `AuthorizationContext(ClientId,WorkspaceId,IReadOnlySet<ProjectId>,IReadOnlySet<string>)`; `GrantDecision Authorize(AuthorizationContext,WorkspaceId,ProjectId,string capability)`.

- [ ] **Step 1:** Write tests for allowlisted project, denied project, revoked grant, expired grant, missing scope and hashed secret non-recovery.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Implement PBKDF2 or ASP.NET PasswordHasher-backed hash verification; never persist raw key.
- [ ] **Step 4:** Run tests and secret scan; expected PASS and no key-like literals.
- [ ] **Step 5:** Commit `feat(auth): add scoped client grants`.

## Phase 2 — PostgreSQL/Redis infrastructure and shared application ports

### Task 2.1: Persistence schema and scope-safe repositories

**Files:**
- Create: `src/Brain.Infrastructure/Persistence/BrainDbContext.cs`
- Create: `src/Brain.Infrastructure/Persistence/Configurations/WorkspaceConfiguration.cs`
- Create: `src/Brain.Infrastructure/Persistence/Configurations/ProjectConfiguration.cs`
- Create: `src/Brain.Infrastructure/Persistence/Repositories/ProjectRepository.cs`
- Create: `tests/Brain.IntegrationTests/Persistence/ProjectIsolationTests.cs`
- Create: `docker-compose.yml`

**Interfaces:** `Task<IReadOnlyList<Project>> ListAsync(WorkspaceId,AuthorizationContext,CancellationToken)` must always filter `WorkspaceId` and allowlisted `ProjectId` before query materialization.

- [ ] **Step 1:** Write Testcontainers PostgreSQL tests with two workspaces and three projects; assert list/search never returns cross-scope rows.
- [ ] **Step 2:** Run integration test; expected FAIL because schema/repository is absent.
- [ ] **Step 3:** Implement EF Core mappings, unique `(WorkspaceId,Slug)` constraint and query methods requiring explicit scope.
- [ ] **Step 4:** Add Redis service to Compose with health check and configure retry/backoff without marking work complete on dependency failure.
- [ ] **Step 5:** Run integration test and `docker compose config`; expected PASS.
- [ ] **Step 6:** Commit `feat(infra): add scope-safe PostgreSQL persistence`.

### Task 2.2: Application ports, result/error contract and audit

**Files:**
- Create: `src/Brain.Application/Common/Result.cs`
- Create: `src/Brain.Application/Common/ProblemError.cs`
- Create: `src/Brain.Application/Common/CorrelationContext.cs`
- Create: `src/Brain.Application/Projects/ListProjects.cs`
- Create: `src/Brain.Application/Projects/GetProjectContext.cs`
- Create: `src/Brain.Application/Audit/IAuditWriter.cs`
- Create: `src/Brain.Infrastructure/Audit/PostgresAuditWriter.cs`
- Test: `tests/Brain.UnitTests/Application/ProjectUseCaseTests.cs`

**Interfaces:** `Task<Result<IReadOnlyList<ProjectSummary>>> ListProjects.ExecuteAsync(ListProjectsRequest,CancellationToken)` and `Task<Result<ProjectContext>> GetProjectContext.ExecuteAsync(GetProjectContextRequest,CancellationToken)`.

- [ ] **Step 1:** Write tests for success, missing scope, denied project, not-found and audit event generation.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Implement handlers using repository interfaces, authorization context and `IAuditWriter`; no transport types in Application.
- [ ] **Step 4:** Run tests; expected PASS.
- [ ] **Step 5:** Commit `feat(application): add shared project use cases`.

## Phase 3 — REST/OpenAPI/Scalar adapter

### Task 3.1: REST endpoints and standard errors

**Files:**
- Create: `src/Brain.Api/Program.cs`
- Create: `src/Brain.Api/Endpoints/ProjectEndpoints.cs`
- Create: `src/Brain.Api/Contracts/ProjectContracts.cs`
- Create: `src/Brain.Api/Middleware/CorrelationMiddleware.cs`
- Create: `src/Brain.Api/Middleware/ProblemDetailsMiddleware.cs`
- Test: `tests/Brain.ContractTests/RestProjectContractTests.cs`

**Interfaces:** `GET /api/v1/projects?workspaceId={id}` and `GET /api/v1/projects/{projectId}/context?workspaceId={id}`; error body is RFC 9457-style Problem Details with `code` and `correlationId`.

- [ ] **Step 1:** Write WebApplicationFactory tests for 200, 401, 403, 404 and cross-project 403; assert stable JSON property names and operation IDs.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Map request DTOs to application requests, add API-key authentication, correlation ID and fail-closed scope validation.
- [ ] **Step 4:** Run contract tests; expected PASS.
- [ ] **Step 5:** Commit `feat(api): expose scoped project REST endpoints`.

### Task 3.2: OpenAPI, Scalar, health and idempotency middleware

**Files:**
- Modify: `src/Brain.Api/Program.cs`
- Create: `src/Brain.Api/Infrastructure/IdempotencyMiddleware.cs`
- Create: `src/Brain.Api/Health/ReadinessHealthCheck.cs`
- Test: `tests/Brain.ContractTests/OpenApiScalarTests.cs`

- [ ] **Step 1:** Write tests asserting `/openapi/v1.json`, `/scalar`, `/health/live`, `/health/ready`, Problem Details schema and `Idempotency-Key` replay behavior.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Register `AddOpenApi`, `MapOpenApi`, `AddOpenApi` metadata and `Scalar.AspNetCore`; expose Scalar/OpenAPI only in Development/Test by default.
- [ ] **Step 4:** Implement idempotency store interface backed by Redis; same key + same request returns original response, same key + different request returns 409.
- [ ] **Step 5:** Run contract tests and `dotnet build Brain.slnx --configuration Release`; expected PASS.
- [ ] **Step 6:** Commit `feat(api): add OpenAPI Scalar health and idempotency`.

## Phase 4 — MCP `stdio` adapter

### Task 4.1: MCP tool schemas and shared application mapping

**Files:**
- Create: `src/Brain.Mcp/Program.cs`
- Create: `src/Brain.Mcp/Tools/ProjectTools.cs`
- Create: `src/Brain.Mcp/Tools/TaskTools.cs`
- Create: `src/Brain.Mcp/Contracts/McpToolErrors.cs`
- Test: `tests/Brain.ContractTests/McpToolContractTests.cs`

**Interfaces:** Tools `list_projects`, `get_project_context`, `search_knowledge`, `get_effective_rules`, `get_task`, `create_task_draft`, `append_task_note`, `report_evidence`; each accepts explicit workspace/project scope where applicable.

- [ ] **Step 1:** Write MCP handshake/schema tests and denial tests for shell, arbitrary file, approval and PASS operations.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Register MCP `stdio` server and map tools to Application handlers; do not inject Infrastructure repositories into tool classes.
- [ ] **Step 4:** Add input size limits, timeout, cancellation, correlation ID and audit for every mutation.
- [ ] **Step 5:** Run MCP contract tests and a local client handshake; expected PASS.
- [ ] **Step 6:** Commit `feat(mcp): add scoped stdio assistant tools`.

## Phase 5 — Developer experience, reusable UI/service rules and evidence

### Task 5.1: Shared client SDK and reusable utilities

**Files:**
- Create: `sdks/brain-client-ts/src/index.ts`
- Create: `sdks/brain-client-csharp/Brain.Client.csproj`
- Create: `src/Brain.SharedKernel/Pagination/PageRequest.cs`
- Create: `src/Brain.SharedKernel/Redaction/SecretRedactor.cs`
- Test: `tests/Brain.UnitTests/Shared/RedactorPaginationTests.cs`

- [ ] **Step 1:** Write tests for pagination limits, UTC storage/Vietnam display conversion, secret redaction and correlation ID propagation.
- [ ] **Step 2:** Run tests; expected FAIL.
- [ ] **Step 3:** Implement pure helpers only for pure transformations; put dependency/policy logic in DI services.
- [ ] **Step 4:** Expose typed client methods generated or hand-written from the OpenAPI contract; do not duplicate endpoint constants across consumers.
- [ ] **Step 5:** Run tests and TypeScript typecheck; expected PASS.

### Task 5.2: Optional Portal shell and CSS conventions

**Files:**
- Create: `src/Brain.Portal/` only after API vertical slice passes
- Create: `src/Brain.Portal/src/styles/tokens.css`
- Create: `src/Brain.Portal/src/styles/utilities.css`
- Create: `src/Brain.Portal/src/components/ProjectScopeBadge.vue`
- Test: `tests/Brain.ContractTests/PortalSmokeTests.md`

- [ ] **Step 1:** Define tokens for spacing, colors, typography and breakpoints 375/768/1024/1440; do not copy magic values into components.
- [ ] **Step 2:** Implement one scoped component with explicit props/emits and no API calls inside presentational component.
- [ ] **Step 3:** Put data access in a feature service/composable; shared partials/components must have one responsibility and stable input contract.
- [ ] **Step 4:** Run browser smoke at all four breakpoints and save screenshots under `evidence/phase-5/portal/`; this task is skipped if Portal is not approved for the current delivery.

### Task 5.3: Galaxy UI/UX design system

**Files:**
- Create: `docs/design/brain-galaxy-uiux.md`
- Create: `src/Brain.Portal/src/styles/galaxy-tokens.css`
- Create: `src/Brain.Portal/src/styles/galaxy-utilities.css`
- Create: `src/Brain.Portal/src/components/GalaxyShell.vue`
- Create: `src/Brain.Portal/src/components/AgentConstellation.vue`
- Create: `src/Brain.Portal/src/components/TaskOrbitCard.vue`
- Test: `tests/Brain.ContractTests/GalaxyVisualChecklist.md`

- [ ] **Step 1:** UIUX sub-agent dùng `brainstorming`, `hallmark` và `design-taste-frontend` để tạo design brief, information hierarchy, interaction states và anti-slop checklist; không viết code trước khi brief được Codex duyệt.
- [ ] **Step 2:** Chốt Galaxy design tokens: nền deep-space nhiều lớp, accent cyan/violet/magenta có contrast đạt WCAG AA, typography rõ, glow dùng tiết chế, motion có reduced-motion fallback, và không dùng starfield gây nhiễu nội dung.
- [ ] **Step 3:** Tạo visual states cho active agent, task pipeline, blocker, review score, evidence và project scope; mỗi trạng thái có text/icon không phụ thuộc màu.
- [ ] **Step 4:** Implement shell/presentational components với props/emits rõ; data fetching nằm ở feature service/composable, không đặt trong partial/presentational component.
- [ ] **Step 5:** Browser/Playwright sub-agent kiểm tra 375/768/1024/1440px, keyboard navigation, focus state, reduced motion và screenshot evidence.
- [ ] **Step 6:** Codex review visual brief + screenshot trước khi cho phép task UI tiếp theo; nếu objection thì UIUX/implementer lặp lại.

## Phase 6 — Full verification and AGY Code Review

### Task 6.1: Verification matrix

**Files:**
- Create: `Implement Plan/Verification-Matrix.md`
- Create: `scripts/verify.ps1`
- Create: `scripts/secret-scan.ps1`

- [ ] **Step 1:** Write `scripts/verify.ps1` to run restore, build, unit, integration, contract, architecture and typecheck commands with `$ErrorActionPreference='Stop'`.
- [ ] **Step 2:** Write tests/checks for no raw secret patterns, cross-project isolation and OpenAPI/MCP smoke.
- [ ] **Step 3:** Run `pwsh -File scripts/verify.ps1`; expected exit code 0 and evidence files for every command.
- [ ] **Step 4:** Run `pwsh -File scripts/secret-scan.ps1`; expected zero findings.

### Task 6.2: AGY self-review và Codex authoritative review checkpoint

**Files:**
- Modify: `Implement Plan/AGY-Code-Review-Checklist.md`
- Create: `evidence/final/agy-code-review-score.md`
- Create: `evidence/final/final-checklist.md`

- [ ] **Step 1:** Codex tạo task từ requirement, ghi scope, acceptance criteria, files/routes, risk, test command, output contract và reviewer rubric.
- [ ] **Step 2:** AGY implement đúng task scope, viết test trước code, chạy build/test/QA, tạo evidence và ghi `AgySelfScore` cùng report finding của chính AGY.
- [ ] **Step 3:** Command runner hoặc Codex chạy lại verification độc lập trên diff AGY; lưu raw output trước khi chấm.
- [ ] **Step 4:** Codex review diff, evidence và AGY report; chấm `CodexScore` theo rubric 100 điểm, ghi finding theo file/vị trí và đối chiếu từng claim.
- [ ] **Step 5:** Nếu `CodexScore < 90`, có objection, Critical/Important finding hoặc evidence thiếu, Codex chuyển task về `fixing` với danh sách yêu cầu sửa cụ thể.
- [ ] **Step 6:** AGY sửa theo yêu cầu, bổ sung regression test/evidence và gửi report vòng mới; lặp Step 2–5 cho đến khi `CodexScore >= 90` và Codex ghi `PASS`.
- [ ] **Step 7:** Chỉ sau khi task PASS, Codex mới mở task phụ thuộc tiếp theo; nếu blocker cần credential/quyết định thì chuyển `Blocked` và báo human owner.

### Task 6.3: Fan-in review cho nhiều AGY sub-agent

**Files:**
- Create: `evidence/final/agent-manifest.json`
- Create: `evidence/final/merged-diff-report.md`
- Modify: `Implement Plan/AGY-Code-Review-Checklist.md`

- [ ] **Step 1:** Coordinator thu agent manifest, scope, owned files, branch/worktree, self-score và evidence của từng sub-agent.
- [ ] **Step 2:** Kiểm tra duplicate ownership, forbidden path, uncommitted unrelated change và dependency order trước merge.
- [ ] **Step 3:** Merge theo thứ tự dependency; nếu conflict thì Coordinator giải quyết bằng contract đã được Codex duyệt, không tự đổi business rule.
- [ ] **Step 4:** Chạy full build/test/contract/security/visual QA trên trạng thái hợp nhất; report từng sub-agent chỉ là input.
- [ ] **Step 5:** Gửi merged diff + raw evidence + AGY Coordinator report cho Codex chấm `CodexScore`; dưới 90 hoặc objection thì chỉ rõ sub-agent/task cần làm lại.

## Phase exit gates

- Phase 0: solution build được, architecture test PASS, checklist/template tồn tại.
- Phase 1: domain và authorization unit tests PASS; cross-scope deny được chứng minh.
- Phase 2: PostgreSQL isolation integration PASS; audit/idempotency ports có test.
- Phase 3: REST/OpenAPI/Scalar/health contract PASS.
- Phase 4: MCP `stdio` handshake/tool contract PASS; prohibited capability denial PASS.
- Phase 5: shared SDK/utilities test PASS; Portal chỉ bắt buộc khi được đưa vào release scope.
- Phase 6: full verification PASS, mọi task có `CodexScore >=90/100`, Codex ghi PASS, không còn objection/critical finding và human owner/lead reviewer xác nhận.

## Traceability

- BRD multi-workspace/isolation: Tasks 1.1, 1.2, 1.3, 2.1, 3.1.
- BRD REST/OpenAPI/Scalar: Tasks 2.2, 3.1, 3.2.
- BRD MCP adapter: Task 4.1.
- BRD reusable partial/service/CSS/utility/helper: Task 5.1, 5.2.
- BRD agent/reviewer/evidence gate: Tasks 0.2, 6.1, 6.2; Codex authoritative reviewer, AGY implementer/self-reviewer, task tiếp theo chỉ mở sau Codex PASS.
- BRD security/audit/idempotency: Tasks 1.3, 2.2, 3.2, 4.1, 6.1.
