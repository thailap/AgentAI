using Brain.Application;
using Brain.Application.Knowledge;
using Brain.Application.Evolution;
using Brain.Application.Interviews;
using Brain.Application.Orchestration;
using Brain.Application.Projects;
using Brain.Application.Providers;
using Brain.Application.Traceability;
using Brain.Application.Conversations;
using Brain.Application.Governance;
using Brain.SharedKernel.Ids;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Brain.Api;

/// <summary>
/// HTTP delivery layer. Runtime composition registers RedisIdempotencyStore in Brain.Bootstrap.
/// </summary>
public static class BrainApiEndpoints
{
    // The executable composition root invokes AddProblemDetails and registers RedisIdempotencyStore.
    public static void Map(WebApplication app, TimeSpan idempotencyTtl)
    {
        app.UseExceptionHandler();
        // Liveness must not resolve infrastructure checks; it only proves the process
        // and HTTP pipeline are alive. Readiness remains the dependency-aware probe.
        app.MapGet("/health/live", () => Results.Ok(new { status = "ok" }));
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
        app.MapHealthChecks("/health");
        if (app.Environment.IsDevelopment() || app.Environment.EnvironmentName.Equals("Test", StringComparison.OrdinalIgnoreCase))
        {
            app.MapGet("/openapi/v1.json", () => Results.Json(new
            {
                openapi = "3.0.3",
                info = new { title = "Brain API", version = "v1" },
                paths = new Dictionary<string, object>
                {
                    ["/health/live"] = new { get = new { operationId = "getHealthLive" } },
                    ["/health/ready"] = new { get = new { operationId = "getHealthReady" } },
                    ["/api/v1/tasks"] = new { post = new { operationId = "createTask" } }
                    , ["/api/v1/conversations/messages"] = new { post = new { operationId = "sendConversationMessage" } }
                    , ["/api/v1/workspaces"] = new { get = new { operationId = "listWorkspaces" } }
                    , ["/api/v1/workspaces/{workspaceId:guid}/projects"] = new { get = new { operationId = "listWorkspaceProjects" } }
                    , ["/api/v1/knowledge/documents"] = new { get = new { operationId = "listKnowledgeDocuments" } }
                    , ["/api/v1/knowledge/documents/{id}"] = new { get = new { operationId = "getKnowledgeDocument" } }
                    , ["/api/v1/knowledge/documents/import"] = new { post = new { operationId = "importKnowledgeDocument" } }
                    , ["/api/v1/providers"] = new { get = new { operationId = "listProviders" }, put = new { operationId = "updateProvider" } }
                    , ["/api/v1/providers/{id}/test"] = new { post = new { operationId = "testProvider" } }
                    , ["/api/v1/providers/{id}/configure"] = new { post = new { operationId = "configureProvider" } }
                    , ["/api/v1/runners/agy/readiness"] = new { get = new { operationId = "getAgyRunnerReadiness" } }
                    , ["/api/v1/runners/agy/heartbeat"] = new { post = new { operationId = "recordAgyRunnerHeartbeat" } }
                    , ["/api/v1/traces/{traceId}"] = new { get = new { operationId = "getTrace" }, post = new { operationId = "appendTraceEvent" } }
                    , ["/api/v1/local/projects/map"] = new { post = new { operationId = "mapLocalProject" } }
                    , ["/api/v1/conversations"] = new { get = new { operationId = "listConversations" }, post = new { operationId = "createConversation" } }
                    , ["/api/v1/conversations/{id}"] = new { patch = new { operationId = "updateConversation" } }
                    , ["/api/v1/conversations/{id}/messages"] = new { get = new { operationId = "listConversationMessages" } }
                    , ["/api/v1/media/youtube/resolve"] = new { get = new { operationId = "resolveYouTubeVideo" } }
                    , ["/api/v1/approvals"] = new { get = new { operationId = "listApprovals" }, post = new { operationId = "createApproval" } }
                    , ["/api/v1/approvals/{id}"] = new { get = new { operationId = "getApproval" } }
                    , ["/api/v1/approvals/{id}/decisions"] = new { post = new { operationId = "decideApproval" } }
                }
            }));
            app.MapGet("/scalar", () => Results.Content("<!doctype html><title>Brain API</title><a href='/openapi/v1.json'>OpenAPI document</a>", "text/html"));
        }

        app.MapGet("/api/v1/traces/{traceId}", async (string traceId, Guid workspaceId, Guid projectId, [FromServices] TraceService traces, CancellationToken ct) =>
            Results.Ok(new { workspaceId, projectId, traceId, events = await traces.GetAsync(workspaceId, projectId, traceId, ct) }));
        app.MapPost("/api/v1/traces/{traceId}", async (string traceId, TraceEventAppendRequest request, [FromServices] TraceService traces, CancellationToken ct) =>
        {
            var created = await traces.AppendAsync(new(request.WorkspaceId, request.ProjectId, traceId, request.Kind ?? "", request.Actor ?? "", request.EntityId ?? "", request.EntityType ?? "", request.IdempotencyKey ?? "", request.FromEventId, request.Relation, request.Data), ct);
            return Results.Created($"/api/v1/traces/{traceId}?workspaceId={request.WorkspaceId}&projectId={request.ProjectId}", new { traceEvent = created });
        });

        app.MapGet("/api/v1/approvals", async (Guid workspaceId, string? projectId, string? status, [FromServices] ApprovalService approvals, CancellationToken ct) =>
        {
            if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId))
                return Results.Problem("workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval scope");
            ApprovalStatus? filter = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<ApprovalStatus>(status, true, out var parsedStatus))
                    return Results.Problem("Unknown approval status.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval status");
                filter = parsedStatus;
            }
            var items = await approvals.ListAsync(workspaceId, projectId.Trim(), filter, ct);
            return Results.Ok(new { approvals = items.Select(ToApprovalResponse) });
        });
        app.MapGet("/api/v1/approvals/{id}", async (string id, Guid workspaceId, string? projectId, [FromServices] ApprovalService approvals, CancellationToken ct) =>
        {
            var result = await approvals.GetAsync(workspaceId, projectId ?? string.Empty, id, ct);
            return result.IsSuccess
                ? Results.Ok(new { approval = ToApprovalResponse(result.Value!) })
                : ToApprovalProblem(result.Error!);
        });
        app.MapPost("/api/v1/approvals", async (HttpRequest http, ApprovalCreateApiRequest request, [FromServices] ApprovalService approvals, CancellationToken ct) =>
        {
            var key = http.Headers["Idempotency-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(key))
                return Results.Problem("Idempotency-Key is required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval request");
            if (!Enum.TryParse<ApprovalActionType>(request.ActionType, true, out var actionType) || !Enum.IsDefined(actionType))
                return Results.Problem("Unknown approval action type.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval request");
            var result = await approvals.CreateAsync(new(
                request.WorkspaceId, request.ProjectId ?? string.Empty, request.TraceId, request.CorrelationId,
                actionType, request.ActionHash ?? string.Empty, request.Target ?? string.Empty,
                request.Actor ?? string.Empty, request.Reason, request.RollbackReference, key), ct);
            if (!result.IsSuccess) return ToApprovalProblem(result.Error!);
            var approval = result.Value!;
            return Results.Created($"/api/v1/approvals/{approval.Id}?workspaceId={approval.WorkspaceId:D}&projectId={Uri.EscapeDataString(approval.ProjectId)}", new { approval = ToApprovalResponse(approval) });
        });
        app.MapPost("/api/v1/approvals/{id}/decisions", async (string id, HttpRequest http, ApprovalDecisionApiRequest request, [FromServices] ApprovalService approvals, CancellationToken ct) =>
        {
            var key = http.Headers["Idempotency-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(key))
                return Results.Problem("Idempotency-Key is required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval decision");
            if (!Enum.TryParse<ApprovalStatus>(request.Status, true, out var status))
                return Results.Problem("Unknown approval decision status.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid approval decision");
            var result = await approvals.DecideAsync(new(
                id, request.WorkspaceId, request.ProjectId ?? string.Empty, status,
                request.ActionHash ?? string.Empty, request.Actor ?? string.Empty,
                request.Reason ?? string.Empty, request.RollbackReference, key), ct);
            if (!result.IsSuccess) return ToApprovalProblem(result.Error!);
            var detail = await approvals.GetAsync(request.WorkspaceId, request.ProjectId ?? string.Empty, id, ct);
            return Results.Ok(new { approval = ToApprovalResponse(detail.Value ?? result.Value!) });
        });

        app.MapGet("/api/v1/workspaces", async (WorkspaceScopeService scopes, CancellationToken ct) =>
        {
            var workspaces = await scopes.ListWorkspacesAsync(ct);
            return Results.Ok(new
            {
                workspaces = workspaces.Select(workspace => new { id = workspace.Id.Value, workspace.Name, workspace.Slug })
            });
        });
        app.MapGet("/api/v1/workspaces/{workspaceId:guid}/projects", async (Guid workspaceId, WorkspaceScopeService scopes, CancellationToken ct) =>
        {
            var result = await scopes.ListProjectsAsync(new WorkspaceId(workspaceId), ct);
            if (!result.IsSuccess) return ToScopeProblem(result.Error!);
            return Results.Ok(new
            {
                workspaceId,
                // Task/conversation scopes use the stable project slug; keep the GUID for APIs that require it.
                projects = result.Value!.Select(project => new { id = project.Slug, projectId = project.Id.Value, project.Name, project.Slug })
            });
        });
        app.MapGet("/api/v1/local/projects", (string? root) =>
        {
            if (string.IsNullOrWhiteSpace(root))
                return Results.Ok(new { root = root ?? string.Empty, projects = Array.Empty<object>() });
            var hostRoot = root.Trim().Replace('\\', '/');
            var marker = "/Project/AGGROW";
            var markerIndex = hostRoot.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            var containerRoot = markerIndex >= 0
                ? "/mnt/aggrow" + hostRoot[(markerIndex + marker.Length)..]
                : hostRoot;
            var fullRoot = Path.GetFullPath(containerRoot);
            if (!Directory.Exists(fullRoot))
                return Results.Ok(new { root = hostRoot, projects = Array.Empty<object>() });
            var projects = Directory.EnumerateDirectories(fullRoot)
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                .Select(path =>
                {
                    var hostPath = path.StartsWith("/mnt/aggrow", StringComparison.OrdinalIgnoreCase)
                        ? "D:/Project/AGGROW" + path["/mnt/aggrow".Length..]
                        : path;
                    return new { id = hostPath, name = Path.GetFileName(path) ?? path, localPath = hostPath };
                })
                .ToArray();
            return Results.Ok(new { root = hostRoot, projects });
        });
        app.MapPost("/api/v1/local/projects/map", async (LocalProjectMapRequest request, [FromServices] LocalProjectMappingService mappings, CancellationToken ct) =>
        {
            var mapping = await mappings.ResolveAsync(request.WorkspaceId, request.LocalPath ?? "", request.Name ?? "", ct);
            return Results.Ok(new { project = new { id = mapping.Slug, projectId = mapping.ProjectId, mapping.Name, slug = mapping.Slug, localPath = request.LocalPath, mapping.NormalizedPath, mapping.MappedAt } });
        });
        app.MapGet("/api/v1/providers", async (Guid? workspaceId, string? projectId, IProviderSettingsStore settings, IAgyRunnerReadinessStore runnerReadiness, ILocalProjectMappingStore mappings, CancellationToken ct) =>
        {
            var providers = await settings.ListAsync(ct);
            var report = await ScopedAgyReadinessAsync(runnerReadiness, mappings, workspaceId, projectId, ct);
            return Results.Ok(new { providers = providers.Select(provider => WithLocalReadiness(provider, report)) });
        });
        app.MapGet("/api/v1/runners/agy/readiness", async (Guid? workspaceId, string? projectId, IAgyRunnerReadinessStore runnerReadiness, ILocalProjectMappingStore mappings, CancellationToken ct) =>
            Results.Ok(new { runner = await ScopedAgyReadinessAsync(runnerReadiness, mappings, workspaceId, projectId, ct) }));
        app.MapPost("/api/v1/runners/agy/heartbeat", async (HttpRequest http, AgyRunnerHeartbeatRequest request, IAgyRunnerReadinessStore runnerReadiness, IConfiguration configuration, CancellationToken ct) =>
        {
            if (!IsRunnerHeartbeatAuthorized(http, configuration)) return Results.Unauthorized();
            if (!IsSafeRunnerHeartbeat(request))
                return Results.Problem("Runner heartbeat contains invalid safe metadata.", statusCode: StatusCodes.Status400BadRequest, title: "runner_heartbeat_invalid");
            var heartbeat = request.Enabled && request.ExecutableAvailable && request.WorkspaceAvailable && request.ModelAvailable
                ? DateTimeOffset.UtcNow
                : (DateTimeOffset?)null;
            await runnerReadiness.RecordAsync(new(
                request.Enabled,
                request.ExecutableAvailable,
                request.WorkspaceAvailable,
                request.Model!.Trim(),
                request.ModelAvailable,
                heartbeat,
                CliVersion: request.CliVersion!.Trim()), ct);
            return Results.Accepted(value: new { accepted = true });
        });
        app.MapGet("/api/v1/media/youtube/resolve", async (string? q, [FromServices] IHttpClientFactory clients, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(q)) return Results.BadRequest(new { error = "query_required" });
            var html = await clients.CreateClient("youtube-resolver").GetStringAsync($"https://www.youtube.com/results?search_query={Uri.EscapeDataString(q.Trim())}", ct);
            var match = System.Text.RegularExpressions.Regex.Match(html, "\\\"videoId\\\":\\\"(?<id>[A-Za-z0-9_-]{11})\\\"");
            return match.Success
                ? Results.Ok(new { videoId = match.Groups["id"].Value, embedUrl = $"https://www.youtube.com/embed/{match.Groups["id"].Value}?autoplay=1" })
                : Results.NotFound(new { error = "youtube_video_not_found" });
        });
        app.MapPut("/api/v1/providers", async (ProviderSafeConfigurationUpdate request, IProviderSettingsStore settings, CancellationToken ct) =>
        {
            var result = await settings.UpdateAsync(request, ct);
            return result.IsSuccess
                ? Results.Ok(new { provider = result.Provider })
                : Results.Problem(result.Message, statusCode: result.Code is "provider_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest, title: result.Code);
        });
        app.MapPost("/api/v1/providers/{id}/configure", async (string id, ProviderConnectionUpdate request, IProviderSettingsStore settings, [FromServices] IProviderSecretVault vault, IProviderConnectionTester tester, CancellationToken ct) =>
        {
            var current = (await settings.ListAsync(ct)).FirstOrDefault(provider => string.Equals(provider.Id, id, StringComparison.OrdinalIgnoreCase));
            if (current is null) return Results.NotFound();
            if (id is not ("groq" or "gemini" or "claude"))
                return Results.Problem("Local runner connections are configured by the Host Worker.", statusCode: StatusCodes.Status400BadRequest, title: "local_provider_managed_by_runner");
            ProviderSecretReference? reference = null;
            if (!string.IsNullOrWhiteSpace(request.ApiKey))
                reference = await vault.StoreAsync(id, request.ApiKey.Trim(), ct);
            var update = await settings.UpdateAsync(new ProviderSafeConfigurationUpdate(
                id, request.Enabled, request.Model, request.Endpoint, request.IsDefault, reference?.Value), ct);
            if (!update.IsSuccess)
                return Results.Problem(update.Message, statusCode: StatusCodes.Status400BadRequest, title: update.Code);
            var health = await tester.TestAsync(id, ct);
            var provider = await settings.RecordHealthAsync(id, health, ct);
            return Results.Ok(new { provider });
        });
        app.MapPost("/api/v1/providers/{id}/test", async (string id, Guid? workspaceId, string? projectId, IProviderSettingsStore settings, IProviderConnectionTester tester, IAgyRunnerReadinessStore runnerReadiness, ILocalProjectMappingStore mappings, CancellationToken ct) =>
        {
            var current = (await settings.ListAsync(ct)).FirstOrDefault(provider => string.Equals(provider.Id, id, StringComparison.OrdinalIgnoreCase));
            if (current is null)
                return Results.NotFound();
            if (id.Equals("antigravity-cli", StringComparison.OrdinalIgnoreCase))
            {
                var fresh = await new AgyRunnerProbeService(runnerReadiness).RequestFreshAsync(TimeSpan.FromSeconds(20), ct);
                if (fresh is null)
                    return Results.Ok(new { provider = current with { Enabled = false, Configured = false, Status = "error", Message = "AGY Host Worker không phản hồi probe mới trong thời gian cho phép.", HeartbeatAt = (DateTimeOffset?)null } });
                var report = await ScopedAgyReadinessAsync(runnerReadiness, mappings, workspaceId, projectId, ct);
                return Results.Ok(new { provider = WithAgyReadiness(current, report) });
            }
            ProviderHealthCheckResult health;
            try { health = await tester.TestAsync(id, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { health = new ProviderHealthCheckResult(false, "provider_test_failed", "Provider connection test failed."); }
            var provider = await settings.RecordHealthAsync(id, health, ct);
            return Results.Ok(new { provider });
        });
        app.MapGet("/api/v1/knowledge/documents", async ([AsParameters] KnowledgeDocumentScopeQuery scope, WorkspaceScopeService scopes, ListKnowledgeDocuments documents, CancellationToken ct) =>
        {
            var scopeResult = await EnsureProjectScopeAsync(scopes, scope.WorkspaceId, scope.ProjectId, ct);
            if (scopeResult is not null) return scopeResult;
            var result = await documents.ExecuteAsync(new WorkspaceId(scope.WorkspaceId), new ProjectId(scope.ProjectId), scope.Q, scope.Limit ?? 20, ct);
            return result.IsSuccess
                ? Results.Ok(new { workspaceId = scope.WorkspaceId, projectId = scope.ProjectId, documents = result.Value })
                : ToKnowledgeProblem(result.Error!);
        });
        app.MapGet("/api/v1/knowledge/documents/{id:guid}", async (Guid id, [AsParameters] KnowledgeDocumentScopeQuery scope, WorkspaceScopeService scopes, GetKnowledgeDocument documents, CancellationToken ct) =>
        {
            var scopeResult = await EnsureProjectScopeAsync(scopes, scope.WorkspaceId, scope.ProjectId, ct);
            if (scopeResult is not null) return scopeResult;
            var result = await documents.ExecuteAsync(new WorkspaceId(scope.WorkspaceId), new ProjectId(scope.ProjectId), id, ct);
            return result.IsSuccess
                ? Results.Ok(new { workspaceId = scope.WorkspaceId, projectId = scope.ProjectId, document = result.Value })
                : Results.NotFound();
        });
        app.MapPost("/api/v1/knowledge/documents/import", async (WikiImportRequest request, WorkspaceScopeService scopes, ImportDocument importer, CancellationToken ct) =>
        {
            var scopeResult = await EnsureProjectScopeAsync(scopes, request.WorkspaceId, request.ProjectId, ct);
            if (scopeResult is not null) return scopeResult;
            if (string.IsNullOrWhiteSpace(request.Content))
                return Results.Problem("content is required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid wiki document");

            var contentType = NormalizeWikiContentType(request.ContentType);
            if (contentType is null)
                return Results.Problem("contentType must be text/plain or text/markdown.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid wiki document");

            var result = await importer.ExecuteAsync(new ImportDocumentRequest(
                new WorkspaceId(request.WorkspaceId),
                new ProjectId(request.ProjectId),
                string.IsNullOrWhiteSpace(request.SourceOwner) ? "wiki" : request.SourceOwner,
                string.IsNullOrWhiteSpace(request.Version) ? "1" : request.Version,
                "user-provided",
                string.IsNullOrWhiteSpace(request.Classification) ? "internal" : request.Classification,
                contentType,
                contentType == "text/markdown" ? ".md" : ".txt",
                request.Content,
                request.Checksum,
                request.Approved,
                Title: request.Title), ct);
            if (!result.IsSuccess) return ToKnowledgeProblem(result.Error!);

            var document = result.Value!;
            return Results.Created($"/api/v1/knowledge/documents/{document.Id}?workspaceId={request.WorkspaceId}&projectId={request.ProjectId}", new
            {
                document = new
                {
                    id = document.Id,
                    workspaceId = request.WorkspaceId,
                    projectId = request.ProjectId,
                    title = string.IsNullOrWhiteSpace(document.Title) ? ExtractWikiTitle(document.Content, document.SourceOwner) : document.Title,
                    content = document.Content,
                    source = document.SourceOwner,
                    state = document.State.ToString(),
                    document.ContentType,
                    document.IsUntrusted
                }
            });
        });

        app.MapGet("/api/v1/astra/evolution", async ([FromServices] IAstraEvolutionStore evolution, CancellationToken ct) =>
            Results.Ok(new { profile = await evolution.GetAsync(ct) }));
        app.MapPost("/api/v1/astra/evolution/events", async (HttpRequest http, AstraEvolutionEventRequest request, [FromServices] IAstraEvolutionStore evolution, CancellationToken ct) =>
        {
            var key = http.Headers["Idempotency-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(request.EvidenceReference) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId))
                return Results.Problem("Idempotency-Key, EvidenceReference, WorkspaceId and ProjectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid evolution event");
            var profile = await evolution.ApplyEventAsync(new AstraEvolutionEvent(key, request.Skill ?? "core", request.Xp, request.EvidenceReference, request.WorkspaceId, request.ProjectId, DateTimeOffset.UtcNow), ct);
            return Results.Ok(new { profile });
        });
        app.MapPost("/api/v1/astra/research", async (AstraResearchRequest request, [FromServices] IAstraMarketResearch research, [FromServices] IAstraEvolutionStore evolution, CancellationToken ct) =>
        {
            var signals = await research.ResearchAsync(request.Keywords ?? [], ct);
            var item = await evolution.SaveResearchAsync(signals, ct);
            return Results.Ok(new { signals = signals.Count, item, profile = await evolution.GetAsync(ct) });
        });
        app.MapGet("/api/v1/astra/research/sessions", async (Guid workspaceId, string? projectId, [FromServices] IAstraEvolutionStore evolution, CancellationToken ct) =>
        {
            if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId)) return Results.BadRequest(new { error = "research_scope_required" });
            return Results.Ok(new { sessions = await evolution.ListResearchSessionsAsync(workspaceId, projectId, ct) });
        });
        app.MapPost("/api/v1/astra/research/sessions", async (HttpRequest http, AstraResearchSessionRequest request, [FromServices] IAstraMarketResearch research, [FromServices] IAstraEvolutionStore evolution, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(http.Headers["Idempotency-Key"].FirstOrDefault()) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId) || request.Keywords is null || request.Keywords.Count == 0)
                return Results.BadRequest(new { error = "research_request_invalid" });
            var session = await evolution.CreateResearchSessionAsync(request.WorkspaceId, request.ProjectId, request.TraceId ?? Guid.NewGuid().ToString("N"), request.Keywords, request.RetryOf, ct);
            try
            {
                await evolution.UpdateResearchSessionAsync(session.Id, ResearchSessionState.researching, 0, cancellationToken: ct);
                var signals = await research.ResearchAsync(request.Keywords, ct);
                var item = await evolution.SaveResearchAsync(signals, ct);
                var completed = await evolution.UpdateResearchSessionAsync(session.Id, ResearchSessionState.completed, signals.Count, item is null ? "No upgrade item recommended." : $"Recommended {item.Name}.", cancellationToken: ct);
                return Results.Ok(new { session = completed, signals = signals.Count, item });
            }
            catch (Exception ex)
            {
                var failed = await evolution.UpdateResearchSessionAsync(session.Id, ResearchSessionState.failed, 0, error: ex.GetType().Name, cancellationToken: ct);
                return Results.Problem("Research failed; retry is available from the session history.", statusCode: 502, title: "research_failed", extensions: new Dictionary<string, object?> { ["session"] = failed });
            }
        });
        app.MapGet("/api/v1/astra/interviews/active", async ([AsParameters] AstraInterviewScopeRequest scope, [FromServices] IAstraInterviewStore interviews, CancellationToken ct) =>
        {
            if (scope.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(scope.ProjectId))
                return Results.Problem("workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid interview scope");
            return Results.Ok(new { session = await interviews.GetActiveAsync(scope.WorkspaceId, scope.ProjectId, ct) });
        });
        app.MapPost("/api/v1/astra/interviews/{id:guid}/answers", async (Guid id, HttpRequest http, AstraInterviewAnswerRequest request, [FromServices] IAstraInterviewStore interviews, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(http.Headers["Idempotency-Key"].FirstOrDefault()) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId) || string.IsNullOrWhiteSpace(request.Answer))
                return Results.Problem("Idempotency-Key, workspaceId, projectId and answer are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid interview answer");
            try
            {
                var session = await interviews.AnswerAsync(id, request.WorkspaceId, request.ProjectId, request.Answer, ct);
                return session is null ? Results.NotFound() : Results.Ok(new { session });
            }
            catch (ArgumentException exception)
            {
                return Results.Problem(exception.Message, statusCode: StatusCodes.Status400BadRequest, title: "Invalid interview answer");
            }
        });

        app.MapPost("/api/v1/tasks", async (HttpRequest http, CreateTaskRequest request, ITaskQueue queue, IIdempotencyStore idempotency, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Text) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId)) return Results.Problem("text, workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid task scope");
            var key = http.Headers["Idempotency-Key"].FirstOrDefault();
            var task = new OrchestrationTask(Guid.NewGuid().ToString("n"), request.Text.Trim(), WorkspaceId: request.WorkspaceId, ProjectId: request.ProjectId.Trim());
            var createdReservation = false;
            if (!string.IsNullOrWhiteSpace(key))
            {
                var reservation = await idempotency.ReserveAsync(key, task, idempotencyTtl, ct);
                if (reservation.IsDuplicate) return Results.Accepted($"/api/v1/tasks/{reservation.Task.Id}", new { id = reservation.Task.Id, state = reservation.Task.State });
                createdReservation = true;
            }
            try { await queue.EnqueueAsync(task, ct); }
            catch
            {
                if (createdReservation && !string.IsNullOrWhiteSpace(key))
                {
                    try { await idempotency.ReleaseAsync(key, task, ct); }
                    catch { /* Preserve queue failure. */ }
                }
                throw;
            }
            return Results.Accepted($"/api/v1/tasks/{task.Id}", new { id = task.Id, state = task.State });
        });
        app.MapPost("/api/v1/tasks/{id}/permissions/approve", async (string id, HttpRequest http, ApprovePermissionRequest request, ITaskQueue queue, IIdempotencyStore idempotency, [FromServices] ApprovalService approvals, CancellationToken ct) =>
        {
            var idempotencyKey = http.Headers["Idempotency-Key"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(idempotencyKey) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId)
                || string.IsNullOrWhiteSpace(request.Permission) || !ApprovalActionHash.IsValid(request.ActionHash))
                return Results.Problem("Idempotency-Key, workspaceId, projectId, permission and actionHash are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid permission approval");
            var projectId = request.ProjectId.Trim();
            var permission = request.Permission.Trim().ToLowerInvariant();
            var target = $"task:{id}:permission:{permission}";
            var canonicalHash = ApprovalActionHash.Compute(request.WorkspaceId, projectId, ApprovalActionType.Permission, target);
            if (!string.Equals(canonicalHash, ApprovalActionHash.Normalize(request.ActionHash!), StringComparison.Ordinal))
                return Results.Problem("The permission action hash does not match the canonical scoped action.", statusCode: StatusCodes.Status409Conflict, title: "approval_action_hash_mismatch");
            if (!await approvals.IsApprovedAsync(request.WorkspaceId, projectId, ApprovalActionType.Permission, target, canonicalHash, ct))
                return Results.Problem("An approved ledger record is required before granting task permission.", statusCode: StatusCodes.Status409Conflict, title: "approval_required");
            var reservationTask = new OrchestrationTask(id, request.WorkspaceId, projectId,
                $"permission-approval:{target}:hash:{canonicalHash}", TaskState.queued);
            var reservation = await idempotency.ReserveAsync(idempotencyKey.Trim(), reservationTask, idempotencyTtl, ct);
            if (reservation.IsDuplicate)
            {
                var sameAction = reservation.Task.Id == reservationTask.Id
                    && reservation.Task.WorkspaceId == reservationTask.WorkspaceId
                    && string.Equals(reservation.Task.ProjectId, reservationTask.ProjectId, StringComparison.Ordinal)
                    && string.Equals(reservation.Task.Payload, reservationTask.Payload, StringComparison.Ordinal);
                return sameAction
                    ? Results.Accepted($"/api/v1/tasks/{id}", new { id, state = "queued", permission, replay = true })
                    : Results.Conflict(new { id, error = "permission_idempotency_conflict" });
            }
            var approved = await queue.ApprovePermissionAsync(id, request.WorkspaceId, projectId, permission, ct);
            if (!approved)
            {
                await idempotency.ReleaseAsync(idempotencyKey.Trim(), reservationTask, ct);
                return Results.NotFound();
            }
            return Results.Accepted($"/api/v1/tasks/{id}", new { id, state = "queued", permission = request.Permission });
        });
        app.MapPost("/api/v1/tasks/{id}/retry", async (string id, RetryTaskRequest request, ITaskQueue queue, CancellationToken ct) =>
        {
            if (request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId))
                return Results.Problem("workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid retry scope");
            var retried = await queue.RetryAsync(id, request.WorkspaceId, request.ProjectId.Trim(), ct);
            return retried ? Results.Accepted($"/api/v1/tasks/{id}", new { id, state = "queued" }) : Results.Conflict(new { id, error = "task_not_retryable" });
        });
        app.MapGet("/api/v1/conversations", async ([AsParameters] ConversationScopeQuery scope, [FromServices] ConversationService conversations, CancellationToken ct) =>
            Results.Ok(new { conversations = await conversations.ListAsync(scope.WorkspaceId, scope.ProjectId ?? "", scope.IncludeArchived, scope.Q, ct) }));
        app.MapGet("/api/v1/conversations/{id}/messages", async (string id, [AsParameters] TaskScopeRequest scope, [FromServices] ConversationService conversations, CancellationToken ct) =>
            Results.Ok(new { messages = await conversations.MessagesAsync(id, scope.WorkspaceId, scope.ProjectId ?? "", ct) }));
        app.MapPost("/api/v1/conversations", async (CreateConversationRequest request, [FromServices] ConversationService conversations, CancellationToken ct) =>
        {
            var id = Guid.NewGuid().ToString("n");
            var topic = await conversations.AddUserMessageAsync(id, request.WorkspaceId, request.ProjectId ?? "", request.Message ?? "Cuộc hội thoại mới", $"topic-{id}", ct);
            return Results.Created($"/api/v1/conversations/{id}", new { conversation = topic });
        });
        app.MapPatch("/api/v1/conversations/{id}", async (string id, UpdateConversationRequest request, [FromServices] ConversationService conversations, CancellationToken ct) =>
        {
            var topic = await conversations.UpdateAsync(id, request.WorkspaceId, request.ProjectId ?? "", request.Title, request.Archived, ct);
            return topic is null ? Results.NotFound() : Results.Ok(new { conversation = topic });
        });
        app.MapPost("/api/v1/conversations/messages", async (HttpRequest http, ConversationMessageRequest request, ITaskQueue queue, IIdempotencyStore idempotency, [FromServices] IAstraInterviewStore interviews, [FromServices] ConversationService conversations, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Message) || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId))
                return Results.Problem("message, workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid conversation scope");

            var key = http.Headers["Idempotency-Key"].FirstOrDefault();
            var conversationId = string.IsNullOrWhiteSpace(request.ConversationId) ? Guid.NewGuid().ToString("n") : request.ConversationId.Trim();
            var provider = string.IsNullOrWhiteSpace(request.Provider) ? "codex" : request.Provider.Trim().ToLowerInvariant();
            // Never put base64 attachment bytes into the AGY command line. On
            // Windows that can exceed CreateProcess' command-line limit and is
            // reported misleadingly as "filename or extension is too long".
            // Persist/stream the binary through a dedicated attachment store in
            // a later step; for now pass bounded metadata only.
            var attachmentContext = request.Attachment is null ? string.Empty :
                $"\n\nAttachment supplied by user: {AttachmentFormatter.Summary(request.Attachment)}";
            var task = new OrchestrationTask(Guid.NewGuid().ToString("n"), $"conversation:{conversationId}:{provider}:{request.Message.Trim()}{attachmentContext}", WorkspaceId: request.WorkspaceId, ProjectId: request.ProjectId.Trim());
            if (!string.IsNullOrWhiteSpace(key))
            {
                var reservation = await idempotency.ReserveAsync(key, task, idempotencyTtl, ct);
                if (reservation.IsDuplicate)
                    return Results.Accepted($"/api/v1/tasks/{reservation.Task.Id}", new ConversationMessageResponse(conversationId, reservation.Task.Id, "queued", "Tin nhắn đã được tiếp nhận; Astra đang chờ Worker xử lý."));
            }

            try
            {
                await queue.EnqueueAsync(task, ct);
                await conversations.AddUserMessageAsync(conversationId, request.WorkspaceId, request.ProjectId.Trim(), request.Message.Trim(), task.Id, ct);
                if (request.Message.Contains("nanobot", StringComparison.OrdinalIgnoreCase))
                    await interviews.EnsureNanobotAsync(request.WorkspaceId, request.ProjectId, ct);
            }
            catch
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    try { await idempotency.ReleaseAsync(key, task, ct); } catch { /* Preserve queue failure. */ }
                }
                throw;
            }

            // No provider is invoked synchronously here. The response is intentionally explicit
            // so the UI never presents a fabricated AI answer while AGY is processing the task.
            return Results.Accepted($"/api/v1/tasks/{task.Id}", new ConversationMessageResponse(conversationId, task.Id, "queued", "Tin nhắn đã được tiếp nhận; Astra đang chờ Worker xử lý."));
        });
        app.MapGet("/api/v1/runtime/summary", async ([AsParameters] TaskScopeRequest scope, ITaskQueue queue, CancellationToken ct) =>
        {
            var scopeError = ValidateScope(scope);
            if (scopeError is not null) return scopeError;
            var tasks = (await queue.SnapshotAsync(ct))
                .Where(x => x.WorkspaceId == scope.WorkspaceId && string.Equals(x.ProjectId, scope.ProjectId, StringComparison.Ordinal))
                .ToArray();
            var active = tasks.Where(x => x.State is TaskState.implementing or TaskState.fixing or TaskState.waiting_codex).ToArray();
            var workers = active.Where(x => !string.IsNullOrWhiteSpace(x.WorkerId)).Select(x => x.WorkerId!).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return Results.Ok(new { workspaceId = scope.WorkspaceId, projectId = scope.ProjectId, totalTasks = tasks.Length, activeTasks = active.Length, queuedTasks = tasks.Count(x => x.State == TaskState.queued), completedTasks = tasks.Count(x => x.State == TaskState.passed), failedTasks = tasks.Count(x => x.State == TaskState.blocked), activeWorkers = workers.Length, workers, capturedAt = DateTimeOffset.UtcNow });
        });
        app.MapGet("/api/v1/tasks", async ([AsParameters] TaskScopeRequest scope, ITaskQueue queue, CancellationToken ct) =>
        {
            var scopeError = ValidateScope(scope);
            if (scopeError is not null) return scopeError;
            var tasks = (await queue.SnapshotAsync(ct)).Where(x => x.WorkspaceId == scope.WorkspaceId && string.Equals(x.ProjectId, scope.ProjectId, StringComparison.Ordinal));
            return Results.Ok(new { workspaceId = scope.WorkspaceId, projectId = scope.ProjectId, tasks = tasks.Select(ToResponse) });
        });
        app.MapGet("/api/v1/tasks/{id}", async (string id, [AsParameters] TaskScopeRequest scope, ITaskQueue queue, CancellationToken ct) =>
        {
            var scopeError = ValidateScope(scope);
            if (scopeError is not null) return scopeError;
            var task = (await queue.SnapshotAsync(ct)).FirstOrDefault(x => x.Id == id && x.WorkspaceId == scope.WorkspaceId && string.Equals(x.ProjectId, scope.ProjectId, StringComparison.Ordinal));
            return task is null ? Results.NotFound() : Results.Ok(new { workspaceId = scope.WorkspaceId, projectId = scope.ProjectId, task = ToResponse(task) });
        });
        app.MapPost("/api/v1/tasks/{id}/codex-decision", async (string id, ApiCodexTaskDecisionRequest request, ICodexTaskDecisionService decisions, CancellationToken ct) =>
        {
            if (request.CodexClientId == Guid.Empty || request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId) || string.IsNullOrWhiteSpace(request.CorrelationId))
                return Results.Problem("Codex client, workspace, project, and correlation id are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid decision scope");
            var result = await decisions.DecideAsync(new CodexTaskDecisionRequest(id, request.Decision, new ClientId(request.CodexClientId), new WorkspaceId(request.WorkspaceId), request.ProjectId, request.CorrelationId, request.Reason), ct);
            if (result.IsSuccess) return Results.Ok(result.Value);
            var status = result.Error?.Code == "task_not_found" ? StatusCodes.Status404NotFound : StatusCodes.Status409Conflict;
            return Results.Problem(result.Error?.Message, statusCode: status, title: result.Error?.Code);
        });
    }

    private static ProviderSafeConfiguration WithAgyReadiness(ProviderSafeConfiguration provider, AgyRunnerReadinessReport report) =>
        provider.Id.Equals("antigravity-cli", StringComparison.OrdinalIgnoreCase)
            ? provider with { Enabled = report.Enabled, Configured = report.Configured, Model = report.Model, Status = report.Status, Message = $"{report.Message} ({report.Code})", HeartbeatAt = report.HeartbeatAt }
            : provider;

    private static ProviderSafeConfiguration WithLocalReadiness(ProviderSafeConfiguration provider, AgyRunnerReadinessReport report)
    {
        if (provider.Id.Equals("antigravity-cli", StringComparison.OrdinalIgnoreCase))
            return WithAgyReadiness(provider, report);
        if (provider.Id.Equals("codex-local", StringComparison.OrdinalIgnoreCase)
            && report.Code is "workspace_scope_missing" or "workspace_mapping_missing")
            return provider with
            {
                Configured = false,
                Status = "not_configured",
                Message = $"{report.Message} ({report.Code})"
            };
        return provider;
    }

    private static async Task<AgyRunnerReadinessReport> ScopedAgyReadinessAsync(
        IAgyRunnerReadinessStore readiness,
        ILocalProjectMappingStore mappings,
        Guid? workspaceId,
        string? projectId,
        CancellationToken ct)
    {
        var report = AgyRunnerReadiness.Evaluate(await readiness.GetAsync(ct), DateTimeOffset.UtcNow);
        if (!report.IsReady) return report;
        if (workspaceId is null || workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId))
            return report with
            {
                IsReady = false,
                Configured = false,
                Status = "not_configured",
                Code = "workspace_scope_missing",
                Message = "Chưa chọn Workspace/Project để kiểm tra AGY runtime."
            };
        var mapping = await mappings.FindAsync(workspaceId.Value, projectId.Trim(), ct);
        return mapping is not null
            ? report
            : report with
            {
                IsReady = false,
                Configured = false,
                Status = "not_configured",
                Code = "workspace_mapping_missing",
                Message = "Project đã chọn chưa được map tới thư mục local."
            };
    }

    private static bool IsRunnerHeartbeatAuthorized(HttpRequest http, IConfiguration configuration)
    {
        var expected = configuration["RunnerHeartbeat:Token"]
            ?? Environment.GetEnvironmentVariable("BRAIN_RUNNER_HEARTBEAT_TOKEN");
        var supplied = http.Headers["X-Runner-Token"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(supplied)) return false;
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
        return expectedBytes.Length == suppliedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
    }

    private static bool IsSafeRunnerHeartbeat(AgyRunnerHeartbeatRequest request) =>
        request.Model is { Length: > 0 and <= 200 }
        && !request.Model.Any(char.IsWhiteSpace)
        && request.CliVersion is { Length: > 0 and <= 80 }
        && Regex.IsMatch(request.CliVersion, "^[A-Za-z0-9][A-Za-z0-9 ._+-]*$");

    private static IResult? ValidateScope(TaskScopeRequest scope) => scope.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(scope.ProjectId)
        ? Results.Problem("workspaceId and projectId are required.", statusCode: StatusCodes.Status400BadRequest, title: "Invalid task scope")
        : null;

    private static async Task<IResult?> EnsureProjectScopeAsync(WorkspaceScopeService scopes, Guid workspaceId, Guid projectId, CancellationToken ct)
    {
        var scope = await scopes.EnsureProjectScopeAsync(new WorkspaceId(workspaceId), new ProjectId(projectId), ct);
        return scope.IsSuccess ? null : ToScopeProblem(scope.Error!);
    }

    private static IResult ToScopeProblem(ProblemError error) =>
        Results.Problem(error.Message, statusCode: error.Code is "scope_required" or "workspace_required" ? StatusCodes.Status400BadRequest : StatusCodes.Status404NotFound, title: error.Code);

    private static IResult ToKnowledgeProblem(ProblemError error) =>
        Results.Problem(error.Message, statusCode: error.Code is "scope_required" or "query_required" or "metadata_required" or "checksum_mismatch" or "content_type_not_allowed" or "extension_not_allowed" or "size_not_allowed" ? StatusCodes.Status400BadRequest : StatusCodes.Status404NotFound, title: error.Code);

    private static string? NormalizeWikiContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return "text/plain";
        var mediaType = contentType.Split(';', 2, StringSplitOptions.TrimEntries)[0];
        return mediaType.Equals("text/plain", StringComparison.OrdinalIgnoreCase) ? "text/plain"
            : mediaType.Equals("text/markdown", StringComparison.OrdinalIgnoreCase) ? "text/markdown"
            : null;
    }

    private static string ExtractWikiTitle(string content, string fallback) =>
        content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))?.TrimStart('#', ' ').Trim() ?? fallback;

    private static object ToResponse(OrchestrationTask task) => new
    {
        id = task.Id,
        title = TextSanitizer.RepairMojibake(TaskTitle(task.Payload)),
        state = task.State.ToString(),
        report = TextSanitizer.RepairMojibake(task.Report),
        evidenceReferences = task.EvidenceReferences ?? [],
        payload = task.Payload,
        attempts = task.Attempts,
        workerId = task.WorkerId,
        leaseUntil = task.LeaseUntil,
        createdAt = task.CreatedAt
    };

    private static object ToApprovalResponse(ApprovalRequest request) => new
    {
        request.Id,
        request.WorkspaceId,
        request.ProjectId,
        request.TraceId,
        request.CorrelationId,
        actionType = request.ActionType.ToString().ToLowerInvariant(),
        request.ActionHash,
        request.Target,
        status = request.Status.ToString().ToLowerInvariant(),
        request.Actor,
        request.Reason,
        request.RollbackReference,
        request.CreatedAt,
        request.UpdatedAt,
        decisions = request.Decisions.Select(decision => new
        {
            decision.Id,
            decision.ApprovalRequestId,
            status = decision.Status.ToString().ToLowerInvariant(),
            decision.ActionHash,
            decision.Actor,
            decision.Reason,
            decision.RollbackReference,
            decision.DecidedAt,
        }),
    };

    private static IResult ToApprovalProblem(ProblemError error) => error.Code switch
    {
        "approval_not_found" => Results.Problem(error.Message, statusCode: StatusCodes.Status404NotFound, title: error.Code),
        "approval_action_hash_mismatch" or "approval_invalid_transition" or "approval_idempotency_conflict" =>
            Results.Problem(error.Message, statusCode: StatusCodes.Status409Conflict, title: error.Code),
        _ => Results.Problem(error.Message, statusCode: StatusCodes.Status400BadRequest, title: error.Code),
    };

    private static string TaskTitle(string payload)
    {
        if (!payload.StartsWith("conversation:", StringComparison.OrdinalIgnoreCase)) return payload;
        var parts = payload.Split(':', 4);
        var title = parts.Length == 4 ? parts[3].Split("\npermission-approved:", 2, StringSplitOptions.None)[0] : string.Empty;
        return !string.IsNullOrWhiteSpace(title) ? title : "Tin nhắn hội thoại";
    }


}

public sealed record CreateTaskRequest(string? Text, Guid WorkspaceId, string? ProjectId);
public sealed record LocalProjectMapRequest(Guid WorkspaceId, string? LocalPath, string? Name);
public sealed record AgyRunnerHeartbeatRequest(
    bool Enabled,
    bool ExecutableAvailable,
    bool WorkspaceAvailable,
    string? Model,
    bool ModelAvailable,
    string? CliVersion);
public sealed record ApprovePermissionRequest(Guid WorkspaceId, string? ProjectId, string? Permission, string? ActionHash);
public sealed record RetryTaskRequest(Guid WorkspaceId, string? ProjectId);
public sealed record ConversationMessageRequest(string? Message, Guid WorkspaceId, string? ProjectId, string? ConversationId = null, string? Provider = null, object? Attachment = null);
public sealed record ConversationScopeQuery(Guid WorkspaceId, string? ProjectId, bool IncludeArchived = false, string? Q = null);
public sealed record CreateConversationRequest(Guid WorkspaceId, string? ProjectId, string? Message);
public sealed record UpdateConversationRequest(Guid WorkspaceId, string? ProjectId, string? Title = null, bool? Archived = null);

public static class AttachmentFormatter
{
    public static string Summary(object attachment)
    {
        if (attachment is not System.Text.Json.JsonElement json || json.ValueKind != System.Text.Json.JsonValueKind.Object)
            return "metadata available";
        var name = json.TryGetProperty("name", out var n) ? n.GetString() : null;
        var type = json.TryGetProperty("type", out var t) ? t.GetString() : null;
        var size = json.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) ? bytes : 0;
        return $"name={name ?? "attachment"}; type={type ?? "application/octet-stream"}; size={size} bytes.";
    }
}
public sealed record ConversationMessageResponse(string ConversationId, string TaskId, string State, string StatusMessage);
public sealed record TaskScopeRequest(Guid WorkspaceId, string? ProjectId);
public sealed record ApiCodexTaskDecisionRequest(Guid CodexClientId, Guid WorkspaceId, string? ProjectId, string? CorrelationId, TaskDecision Decision, string? Reason = null);
public sealed record KnowledgeDocumentScopeQuery(Guid WorkspaceId, Guid ProjectId, string? Q = null, int? Limit = null);
public sealed record WikiImportRequest(Guid WorkspaceId, Guid ProjectId, string? Content, string? ContentType = null, string? SourceOwner = null, string? Version = null, string? Classification = null, string? Checksum = null, bool Approved = false, string? Title = null);
public sealed record AstraEvolutionEventRequest(string? Skill, int Xp, string? EvidenceReference, Guid WorkspaceId, string? ProjectId);
public sealed record AstraResearchRequest(IReadOnlyCollection<string>? Keywords = null);
public sealed record AstraResearchSessionRequest(Guid WorkspaceId, string? ProjectId, IReadOnlyCollection<string>? Keywords = null, string? TraceId = null, Guid? RetryOf = null);
public sealed record TraceEventAppendRequest(Guid WorkspaceId, Guid ProjectId, string? Kind, string? Actor, string? EntityId, string? EntityType, string? IdempotencyKey, string? FromEventId = null, string? Relation = null, string? Data = null);
public sealed record AstraInterviewScopeRequest(Guid WorkspaceId, string? ProjectId);
public sealed record AstraInterviewAnswerRequest(Guid WorkspaceId, string? ProjectId, string? Answer);
public sealed record ApprovalCreateApiRequest(Guid WorkspaceId, string? ProjectId, string? TraceId, string? CorrelationId, string? ActionType, string? ActionHash, string? Target, string? Actor, string? Reason = null, string? RollbackReference = null);
public sealed record ApprovalDecisionApiRequest(Guid WorkspaceId, string? ProjectId, string? Status, string? ActionHash, string? Actor, string? Reason, string? RollbackReference = null);

public sealed class RedisReadinessHealthCheck(IIdempotencyReadinessProbe probe) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try { await probe.PingAsync(); return HealthCheckResult.Healthy("Redis is reachable."); }
        catch (Exception exception) { return HealthCheckResult.Unhealthy("Redis is required for task idempotency.", exception); }
    }
}
