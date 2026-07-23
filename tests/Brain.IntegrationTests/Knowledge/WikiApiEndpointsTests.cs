using System.Net;
using System.Net.Http.Json;
using Brain.Api;
using Brain.Application;
using Brain.Application.Knowledge;
using Brain.Application.Governance;
using Brain.Application.Projects;
using Brain.Application.Providers;
using Brain.Application.Orchestration;
using Brain.Domain.Projects;
using Brain.Domain.Workspaces;
using Brain.Infrastructure.Knowledge;
using Brain.SharedKernel.Ids;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace Brain.IntegrationTests.Knowledge;

public sealed class WikiApiEndpointsTests
{
    [Fact]
    public async Task Approval_endpoints_require_hash_and_keep_records_inside_the_selected_project()
    {
        await using var host = await WikiApiHost.StartAsync();
        var approvalHash = CanonicalApprovalHash(host.WorkspaceId, "project-one", "skill", "nanobot-skill");
        var missingHash = new HttpRequestMessage(HttpMethod.Post, "/api/v1/approvals")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", traceId = "trace-1", actionType = "skill", target = "nanobot-skill", actor = "human-owner" })
        };
        missingHash.Headers.Add("Idempotency-Key", "approval-api-1");
        Assert.Equal(HttpStatusCode.BadRequest, (await host.Client.SendAsync(missingHash)).StatusCode);

        var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/approvals")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", traceId = "trace-1", actionType = "skill", actionHash = approvalHash, target = "nanobot-skill", actor = "human-owner", reason = "Review install" })
        };
        create.Headers.Add("Idempotency-Key", "approval-api-2");
        var createdResponse = await host.Client.SendAsync(create);
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        using var createdBody = await createdResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();
        var id = createdBody!.RootElement.GetProperty("approval").GetProperty("id").GetString();

        using var sameProject = await host.Client.GetFromJsonAsync<System.Text.Json.JsonDocument>($"/api/v1/approvals?workspaceId={host.WorkspaceId:D}&projectId=project-one");
        using var otherProject = await host.Client.GetFromJsonAsync<System.Text.Json.JsonDocument>($"/api/v1/approvals?workspaceId={host.WorkspaceId:D}&projectId=other-project");
        Assert.Single(sameProject!.RootElement.GetProperty("approvals").EnumerateArray());
        Assert.Empty(otherProject!.RootElement.GetProperty("approvals").EnumerateArray());

        var decide = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/approvals/{id}/decisions")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", status = "approved", actionHash = approvalHash, actor = "human-owner", reason = "Reviewed" })
        };
        decide.Headers.Add("Idempotency-Key", "approval-decision-1");
        Assert.Equal(HttpStatusCode.OK, (await host.Client.SendAsync(decide)).StatusCode);

        using var detail = await host.Client.GetFromJsonAsync<System.Text.Json.JsonDocument>($"/api/v1/approvals/{id}?workspaceId={host.WorkspaceId:D}&projectId=project-one");
        Assert.Equal("approved", detail!.RootElement.GetProperty("approval").GetProperty("status").GetString());
        Assert.Single(detail.RootElement.GetProperty("approval").GetProperty("decisions").EnumerateArray());
    }

    [Fact]
    public async Task Permission_approval_requires_idempotency_canonical_hash_and_an_approved_ledger_record()
    {
        await using var host = await WikiApiHost.StartAsync();
        const string taskId = "task-permission-1";
        const string permission = "unsandboxed";
        var target = $"task:{taskId}:permission:{permission}";
        var hash = CanonicalApprovalHash(host.WorkspaceId, "project-one", "permission", target);

        var missingKey = await host.Client.PostAsJsonAsync($"/api/v1/tasks/{taskId}/permissions/approve", new
        {
            workspaceId = host.WorkspaceId, projectId = "project-one", permission, actionHash = hash
        });
        Assert.Equal(HttpStatusCode.BadRequest, missingKey.StatusCode);

        var missingHash = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/permissions/approve")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", permission })
        };
        missingHash.Headers.Add("Idempotency-Key", "permission-gate-missing-hash");
        Assert.Equal(HttpStatusCode.BadRequest, (await host.Client.SendAsync(missingHash)).StatusCode);

        var noLedger = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/permissions/approve")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", permission, actionHash = hash })
        };
        noLedger.Headers.Add("Idempotency-Key", "permission-gate-1");
        Assert.Equal(HttpStatusCode.Conflict, (await host.Client.SendAsync(noLedger)).StatusCode);
        Assert.Equal(0, host.TaskQueue.PermissionApprovals);

        var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/approvals")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", traceId = taskId, actionType = "permission", actionHash = hash, target, actor = "astra" })
        };
        create.Headers.Add("Idempotency-Key", "permission-request-1");
        var created = await host.Client.SendAsync(create);
        using var createdBody = await created.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();
        var approvalId = createdBody!.RootElement.GetProperty("approval").GetProperty("id").GetString();

        var decide = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/approvals/{approvalId}/decisions")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", status = "approved", actionHash = hash, actor = "human-owner", reason = "Approved" })
        };
        decide.Headers.Add("Idempotency-Key", "permission-decision-1");
        Assert.Equal(HttpStatusCode.OK, (await host.Client.SendAsync(decide)).StatusCode);

        var approved = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/permissions/approve")
        {
            Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", permission, actionHash = hash })
        };
        approved.Headers.Add("Idempotency-Key", "permission-gate-2");
        Assert.Equal(HttpStatusCode.Accepted, (await host.Client.SendAsync(approved)).StatusCode);
        Assert.Equal(1, host.TaskQueue.PermissionApprovals);

        var replay = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/permissions/approve") { Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", permission, actionHash = hash }) };
        replay.Headers.Add("Idempotency-Key", "permission-gate-2");
        Assert.Equal(HttpStatusCode.Accepted, (await host.Client.SendAsync(replay)).StatusCode);
        Assert.Equal(1, host.TaskQueue.PermissionApprovals);

        var conflict = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/permissions/approve") { Content = JsonContent.Create(new { workspaceId = host.WorkspaceId, projectId = "project-one", permission = "network", actionHash = CanonicalApprovalHash(host.WorkspaceId, "project-one", "permission", $"task:{taskId}:permission:network") }) };
        conflict.Headers.Add("Idempotency-Key", "permission-gate-2");
        Assert.Equal(HttpStatusCode.Conflict, (await host.Client.SendAsync(conflict)).StatusCode);
    }

    private static string CanonicalApprovalHash(Guid workspaceId, string projectId, string actionType, string target) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"v1|{workspaceId:D}|{projectId}|{actionType}|{target}"))).ToLowerInvariant();

    [Fact]
    public async Task Import_accepts_portal_body_without_content_type_and_returns_document_contract()
    {
        await using var host = await WikiApiHost.StartAsync();

        var response = await host.Client.PostAsJsonAsync("/api/v1/knowledge/documents/import", new
        {
            title = "Runbook deployment",
            content = "Roll out the release in stages.",
            workspaceId = host.WorkspaceId,
            projectId = host.ProjectId
        });

        Assert.True(response.StatusCode == HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();
        var document = body!.RootElement.GetProperty("document");
        Assert.Equal("Runbook deployment", document.GetProperty("title").GetString());
        Assert.Equal("Roll out the release in stages.", document.GetProperty("content").GetString());
        Assert.Equal(host.WorkspaceId, document.GetProperty("workspaceId").GetGuid());
        Assert.Equal(host.ProjectId, document.GetProperty("projectId").GetGuid());
    }

    [Fact]
    public async Task Import_rejects_project_that_does_not_belong_to_workspace()
    {
        await using var host = await WikiApiHost.StartAsync();

        var response = await host.Client.PostAsJsonAsync("/api/v1/knowledge/documents/import", new
        {
            title = "Cross scope",
            content = "Must not be written.",
            workspaceId = host.WorkspaceId,
            projectId = host.OtherProjectId
        });

        Assert.True(response.StatusCode == HttpStatusCode.NotFound, await response.Content.ReadAsStringAsync());
        Assert.Empty(host.Documents.Documents);
    }

    [Fact]
    public async Task Openapi_lists_workspace_project_navigation_route()
    {
        await using var host = await WikiApiHost.StartAsync();

        var response = await host.Client.GetAsync("/openapi/v1.json");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        using var document = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();

        Assert.True(document!.RootElement.GetProperty("paths").TryGetProperty("/api/v1/workspaces/{workspaceId:guid}/projects", out _));
        Assert.True(document.RootElement.GetProperty("paths").TryGetProperty("/api/v1/runners/agy/readiness", out _));
    }

    [Fact]
    public async Task Provider_list_overlays_host_runner_readiness_and_test_requests_a_fresh_probe()
    {
        var observedAt = DateTimeOffset.UtcNow;
        var runner = new FreshProbeStore(observedAt);
        await using var host = await WikiApiHost.StartAsync(runner);

        using var list = await host.Client.GetFromJsonAsync<System.Text.Json.JsonDocument>($"/api/v1/providers?workspaceId={host.WorkspaceId:D}&projectId=project-one");
        var agy = list!.RootElement.GetProperty("providers").EnumerateArray().Single(x => x.GetProperty("id").GetString() == "antigravity-cli");
        Assert.True(agy.GetProperty("configured").GetBoolean());
        Assert.Equal("ready", agy.GetProperty("status").GetString());
        Assert.Equal(observedAt, agy.GetProperty("heartbeatAt").GetDateTimeOffset());

        var response = await host.Client.PostAsync($"/api/v1/providers/antigravity-cli/test?workspaceId={host.WorkspaceId:D}&projectId=project-one", null);

        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        Assert.Equal(1, runner.ProbeRequests);
        using var tested = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonDocument>();
        Assert.Equal("ready", tested!.RootElement.GetProperty("provider").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Provider_readiness_is_blocked_when_selected_project_has_no_local_mapping()
    {
        var observedAt = DateTimeOffset.UtcNow;
        await using var host = await WikiApiHost.StartAsync(new FreshProbeStore(observedAt));

        using var list = await host.Client.GetFromJsonAsync<System.Text.Json.JsonDocument>(
            $"/api/v1/providers?workspaceId={host.WorkspaceId:D}&projectId=unmapped-project");
        var agy = list!.RootElement.GetProperty("providers").EnumerateArray()
            .Single(x => x.GetProperty("id").GetString() == "antigravity-cli");
        var codex = list.RootElement.GetProperty("providers").EnumerateArray()
            .Single(x => x.GetProperty("id").GetString() == "codex-local");

        Assert.Equal("not_configured", agy.GetProperty("status").GetString());
        Assert.Contains("workspace_mapping_missing", agy.GetProperty("message").GetString());
        Assert.Equal("not_configured", codex.GetProperty("status").GetString());
        Assert.Contains("workspace_mapping_missing", codex.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Authenticated_runner_heartbeat_accepts_only_safe_fields_and_persists_version()
    {
        const string token = "test-runner-token-42";
        var store = new AgyRunnerReadinessStore();
        await using var host = await WikiApiHost.StartAsync(store, token);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/runners/agy/heartbeat")
        {
            Content = JsonContent.Create(new
            {
                enabled = true,
                executableAvailable = true,
                workspaceAvailable = true,
                model = AgyRunnerReadiness.RequiredModel,
                modelAvailable = true,
                cliVersion = "agy 1.4.2"
            })
        };
        request.Headers.Add("X-Runner-Token", token);

        var response = await host.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var snapshot = await store.GetAsync();
        Assert.NotNull(snapshot);
        Assert.Equal("agy 1.4.2", snapshot!.CliVersion);
        Assert.NotNull(snapshot.HeartbeatAt);
    }

    [Fact]
    public async Task Runner_heartbeat_rejects_missing_authentication()
    {
        await using var host = await WikiApiHost.StartAsync(new AgyRunnerReadinessStore(), "required-token");

        var response = await host.Client.PostAsJsonAsync("/api/v1/runners/agy/heartbeat", new
        {
            enabled = true,
            executableAvailable = true,
            workspaceAvailable = true,
            model = AgyRunnerReadiness.RequiredModel,
            modelAvailable = true,
            cliVersion = "agy 1.4.2"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed class WikiApiHost(WebApplication app, HttpClient client, Guid workspaceId, Guid projectId, Guid otherProjectId, DocumentImportStore documents, RecordingTaskQueue taskQueue) : IAsyncDisposable
    {
        public HttpClient Client => client;
        public Guid WorkspaceId => workspaceId;
        public Guid ProjectId => projectId;
        public Guid OtherProjectId => otherProjectId;
        public DocumentImportStore Documents => documents;
        public RecordingTaskQueue TaskQueue => taskQueue;

        public static async Task<WikiApiHost> StartAsync(IAgyRunnerReadinessStore? runnerReadiness = null, string? runnerToken = null)
        {
            var workspaceId = Guid.NewGuid();
            var projectId = Guid.NewGuid();
            var otherWorkspaceId = Guid.NewGuid();
            var otherProjectId = Guid.NewGuid();
            var documents = new DocumentImportStore();
            var taskQueue = new RecordingTaskQueue();
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RunnerHeartbeat:Token"] = runnerToken
            });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddProblemDetails();
            builder.Services.AddExceptionHandler(_ => { });
            builder.Services.AddHealthChecks();
            builder.Services.AddSingleton<IProviderSettingsStore, ProviderSettingsStore>();
            builder.Services.AddSingleton(runnerReadiness ?? new AgyRunnerReadinessStore());
            builder.Services.AddSingleton<IProviderConnectionTester, NoopProviderConnectionTester>();
            builder.Services.AddSingleton<ILocalProjectMappingStore>(new TestLocalProjectMappingStore(
                new LocalProjectMapping(projectId, workspaceId, "D:/Project/AGGROW/AGENTAI", "Project one", "project-one", DateTimeOffset.UtcNow)));
            builder.Services.AddSingleton<ITaskQueue>(taskQueue);
            builder.Services.AddSingleton<IIdempotencyStore, NoopIdempotencyStore>();
            builder.Services.AddSingleton<ICodexTaskDecisionService, NoopCodexTaskDecisionService>();
            builder.Services.AddSingleton<IApprovalStore, MemoryApprovalStore>();
            builder.Services.AddSingleton<ApprovalService>();
            builder.Services.AddSingleton<IDocumentImportStore>(documents);
            builder.Services.AddScoped<ImportDocument>();
            builder.Services.AddSingleton<IKnowledgeDocumentReader, EmptyDocumentReader>();
            builder.Services.AddScoped<ListKnowledgeDocuments>();
            builder.Services.AddScoped<GetKnowledgeDocument>();
            var scopes = new TestScopeStore(
                Workspace.Create(new WorkspaceId(workspaceId), "Workspace one", "workspace-one"),
                Project.Create(new ProjectId(projectId), new WorkspaceId(workspaceId), "Project one", "project-one"),
                Workspace.Create(new WorkspaceId(otherWorkspaceId), "Workspace two", "workspace-two"),
                Project.Create(new ProjectId(otherProjectId), new WorkspaceId(otherWorkspaceId), "Project two", "project-two"));
            builder.Services.AddSingleton<IWorkspaceScopeStore>(scopes);
            builder.Services.AddSingleton<IDocumentImportScopeGuard>(scopes);
            builder.Services.AddScoped<WorkspaceScopeService>();

            var app = builder.Build();
            BrainApiEndpoints.Map(app, TimeSpan.FromMinutes(1));
            await app.StartAsync();
            var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            return new WikiApiHost(app, client, workspaceId, projectId, otherProjectId, documents, taskQueue);
        }

        public async ValueTask DisposeAsync()
        {
            client.Dispose();
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private sealed class TestLocalProjectMappingStore(params LocalProjectMapping[] mappings) : ILocalProjectMappingStore
    {
        public Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default) =>
            Task.FromResult<LocalProjectMapping?>(mappings.SingleOrDefault(mapping =>
                mapping.WorkspaceId == workspaceId
                && (mapping.ProjectId.ToString("D").Equals(projectKey, StringComparison.OrdinalIgnoreCase)
                    || mapping.Slug.Equals(projectKey, StringComparison.OrdinalIgnoreCase))));
    }

    private sealed class FreshProbeStore(DateTimeOffset observedAt) : IAgyRunnerReadinessStore
    {
        private readonly DateTimeOffset _observedAt = observedAt;
        private DateTimeOffset? _completedProbe;
        public int ProbeRequests { get; private set; }
        public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RecordAsync(AgyRunnerReadinessSnapshot snapshot, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AgyRunnerReadinessSnapshot?> GetAsync(CancellationToken ct = default) => Task.FromResult<AgyRunnerReadinessSnapshot?>(new(true, true, true, AgyRunnerReadiness.RequiredModel, true, _observedAt, _observedAt, _completedProbe));
        public Task<DateTimeOffset> RequestProbeAsync(CancellationToken ct = default) { ProbeRequests++; _completedProbe = _observedAt - TimeSpan.FromMilliseconds(1); return Task.FromResult(_completedProbe.Value); }
        public Task<DateTimeOffset?> GetProbeRequestedAtAsync(CancellationToken ct = default) => Task.FromResult<DateTimeOffset?>(null);
        public Task CompleteProbeAsync(AgyRunnerReadinessSnapshot snapshot, DateTimeOffset requestedAt, CancellationToken ct = default) { _completedProbe = requestedAt; return Task.CompletedTask; }
    }

    private sealed class TestScopeStore(params object[] items) : IWorkspaceScopeStore, IDocumentImportScopeGuard
    {
        private readonly IReadOnlyList<Workspace> _workspaces = items.OfType<Workspace>().ToList();
        private readonly IReadOnlyList<Project> _projects = items.OfType<Project>().ToList();

        public Task<IReadOnlyList<Workspace>> ListWorkspacesAsync(CancellationToken ct = default) => Task.FromResult(_workspaces);
        public Task<Workspace?> GetWorkspaceAsync(WorkspaceId workspaceId, CancellationToken ct = default) => Task.FromResult(_workspaces.SingleOrDefault(workspace => workspace.Id == workspaceId));
        public Task<IReadOnlyList<Project>> ListProjectsAsync(WorkspaceId workspaceId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Project>>(_projects.Where(project => project.WorkspaceId == workspaceId).ToList());
        public Task<Project?> GetProjectAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) => Task.FromResult(_projects.SingleOrDefault(project => project.WorkspaceId == workspaceId && project.Id == projectId));
        public async Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) =>
            await GetProjectAsync(workspaceId, projectId, ct) is not null;
    }

    private sealed class NoopProviderConnectionTester : IProviderConnectionTester
    {
        public Task<ProviderHealthCheckResult> TestAsync(string providerId, CancellationToken ct = default) =>
            Task.FromResult(new ProviderHealthCheckResult(true, "ready", "Test host."));
    }

    private sealed class EmptyDocumentReader : IKnowledgeDocumentReader
    {
        public Task<IReadOnlyList<KnowledgeDocumentSummary>> ListAsync(WorkspaceId workspaceId, ProjectId projectId, string? query, int limit, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KnowledgeDocumentSummary>>([]);

        public Task<KnowledgeDocumentDetail?> GetAsync(WorkspaceId workspaceId, ProjectId projectId, Guid documentId, CancellationToken ct = default) =>
            Task.FromResult<KnowledgeDocumentDetail?>(null);
    }

    private sealed class RecordingTaskQueue : ITaskQueue
    {
        public int PermissionApprovals { get; private set; }
        public Task EnqueueAsync(OrchestrationTask task, CancellationToken ct = default) => Task.CompletedTask;
        public Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default) => Task.FromResult<OrchestrationTask?>(null);
        public Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default) => Task.CompletedTask;
        public Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default) => Task.CompletedTask;
        public Task ReclaimExpiredAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OrchestrationTask>>([]);
        public Task<bool> ApprovePermissionAsync(string id, Guid workspaceId, string projectId, string permission, CancellationToken ct = default)
        {
            PermissionApprovals++;
            return Task.FromResult(true);
        }
    }

    private sealed class NoopIdempotencyStore : IIdempotencyStore
    {
        private readonly Dictionary<string, OrchestrationTask> values = new(StringComparer.Ordinal);
        public Task<IdempotencyReservation> ReserveAsync(string key, OrchestrationTask task, TimeSpan timeToLive, CancellationToken ct = default)
        {
            if (values.TryGetValue(key, out var existing)) return Task.FromResult(new IdempotencyReservation(true, existing));
            values[key] = task; return Task.FromResult(new IdempotencyReservation(false, task));
        }
        public Task<bool> ReleaseAsync(string key, OrchestrationTask task, CancellationToken ct = default) => Task.FromResult(values.Remove(key));
    }

    private sealed class NoopCodexTaskDecisionService : ICodexTaskDecisionService
    {
        public Task<Result<CodexTaskDecisionResult>> DecideAsync(CodexTaskDecisionRequest request, CancellationToken ct = default) =>
            Task.FromResult(Result<CodexTaskDecisionResult>.Failure(new("task_not_found", "Test host.")));
    }

    private sealed class MemoryApprovalStore : IApprovalStore
    {
        private readonly List<ApprovalRequest> requests = [];
        private readonly List<ApprovalDecision> decisions = [];
        public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<ApprovalRequest> CreateAsync(ApprovalRequestDraft draft, CancellationToken ct = default)
        {
            var existing = requests.SingleOrDefault(x => x.WorkspaceId == draft.WorkspaceId && x.ProjectId == draft.ProjectId && x.IdempotencyKey == draft.IdempotencyKey);
            if (existing is not null) return Task.FromResult(existing);
            var created = ApprovalRequest.Create(draft); requests.Add(created); return Task.FromResult(created);
        }
        public Task<ApprovalRequest?> GetAsync(Guid workspaceId, string projectId, string id, CancellationToken ct = default) => Task.FromResult(requests.SingleOrDefault(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.Id == id));
        public Task<IReadOnlyList<ApprovalRequest>> ListAsync(Guid workspaceId, string projectId, ApprovalStatus? status = null, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ApprovalRequest>>(requests.Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && (!status.HasValue || x.Status == status)).ToList());
        public Task<ApprovalDecisionResult> DecideAsync(ApprovalDecisionDraft draft, CancellationToken ct = default)
        {
            var request = requests.Single(x => x.Id == draft.ApprovalRequestId && x.WorkspaceId == draft.WorkspaceId && x.ProjectId == draft.ProjectId);
            var decision = ApprovalDecision.Create(draft); decisions.Add(decision);
            var updated = request with { Status = draft.Status, UpdatedAt = draft.DecidedAt };
            requests[requests.IndexOf(request)] = updated;
            return Task.FromResult(new ApprovalDecisionResult(updated, decision));
        }
        public Task<IReadOnlyList<ApprovalDecision>> ListDecisionsAsync(Guid workspaceId, string projectId, string approvalRequestId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ApprovalDecision>>(decisions.Where(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.ApprovalRequestId == approvalRequestId).ToList());
    }
}
