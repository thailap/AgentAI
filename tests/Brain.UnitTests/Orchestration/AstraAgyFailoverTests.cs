using Brain.Application.Conversations;
using Brain.Application.Knowledge;
using Brain.Application.Orchestration;
using Brain.Application.Projects;
using Brain.Application.Providers;
using Brain.Infrastructure.Orchestration;
using Brain.Worker.Agents;
using Brain.Worker.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class AstraAgyFailoverTests
{
    [Fact]
    public async Task Unavailable_agy_fails_over_to_healthy_codex_when_policy_allows()
    {
        var result = await RunAsync(allowCodexFailover: true, codexHealthy: true);

        Assert.Equal(TaskState.passed, result.Task.State);
        Assert.Contains("codex-failover-ok", result.Task.Report);
        Assert.Equal(1, result.Codex.SubmitCount);
        Assert.Equal(0, result.Agy.StartCount);
    }

    [Fact]
    public async Task Unavailable_agy_is_visibly_blocked_when_failover_policy_denies_codex()
    {
        var result = await RunAsync(allowCodexFailover: false, codexHealthy: true);

        Assert.Equal(TaskState.blocked, result.Task.State);
        Assert.Contains("runner-unavailable:runner_unreachable", result.Task.Report);
        Assert.Equal(0, result.Codex.SubmitCount);
        Assert.Equal(0, result.Agy.StartCount);
    }

    [Fact]
    public async Task Unavailable_agy_is_visibly_blocked_when_codex_is_unhealthy()
    {
        var result = await RunAsync(allowCodexFailover: true, codexHealthy: false);

        Assert.Equal(TaskState.blocked, result.Task.State);
        Assert.Contains("runner-unavailable:runner_unreachable", result.Task.Report);
        Assert.Equal(0, result.Codex.SubmitCount);
    }

    private static async Task<RunResult> RunAsync(bool allowCodexFailover, bool codexHealthy)
    {
        var root = Path.Combine(Path.GetTempPath(), $"astra-failover-{Guid.NewGuid():N}");
        var queueFile = Path.Combine(root, "queue.json");
        Directory.CreateDirectory(root);
        try
        {
            var workspaceId = Guid.NewGuid();
            var mapping = new LocalProjectMapping(Guid.NewGuid(), workspaceId,
                LocalProjectMappingService.NormalizePath(root), "Project", "project", DateTimeOffset.UtcNow);
            var queue = new FileTaskQueue(queueFile);
            await queue.EnqueueAsync(new("failover", "conversation:c1:astra:hello", WorkspaceId: workspaceId, ProjectId: "project"));
            var agy = new TrackingAgyAdapter();
            var codex = new TrackingCodexAdapter();
            var router = new ProviderRouter(new ProviderRegistry(
                ProviderProfiles.CreateDefault(agyHealthy: false, codexHealthy: codexHealthy)));
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Astra:AllowCodexFailover"] = allowCodexFailover.ToString()
            }).Build();
            var conversations = new ConversationService(new MemoryConversationStore());
            var resolver = new AgyProjectWorkspaceResolver(new MappingStore(mapping), new AgyRunnerOptions { AllowedWorkspaceRoot = root });
            var executor = new global::AgyTaskExecutor(
                agy, codex, router, queue, new EmptyKnowledgeStore(),
                NullLogger<global::AgyTaskExecutor>.Instance, configuration, conversations,
                new AgyRunnerReadinessStore(), resolver);
            var worker = new global::Worker(queue, executor, NullLogger<global::Worker>.Instance, conversations: conversations);

            await worker.ProcessNextAsync(CancellationToken.None);

            return new((await queue.SnapshotAsync()).Single(), agy, codex);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed record RunResult(OrchestrationTask Task, TrackingAgyAdapter Agy, TrackingCodexAdapter Codex);

    private sealed class MappingStore(LocalProjectMapping mapping) : ILocalProjectMappingStore
    {
        public Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default) =>
            Task.FromResult<LocalProjectMapping?>(mapping.WorkspaceId == workspaceId && mapping.Slug == projectKey ? mapping : null);
    }

    private sealed class TrackingAgyAdapter : IAgyAdapter
    {
        public int StartCount { get; private set; }
        public AgentKind Kind => AgentKind.Agy;
        public IReadOnlyCollection<string> GetCapabilities() => [];
        public Task<AgyExecution> StartExecutionAsync(AgyExecutionRequest request, CancellationToken ct = default) { StartCount++; throw new InvalidOperationException("AGY must not start while unavailable."); }
        public async IAsyncEnumerable<AgyEvent> StreamEventsAsync(string executionId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default) { await Task.CompletedTask; yield break; }
        public Task CancelExecutionAsync(string executionId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyCollection<AgyArtifact>> CollectArtifactsAsync(string executionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<AgyArtifact>>([]);
        public Task ReportHeartbeatAsync(string executionId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AgyExecutionStatus> GetStatusAsync(string executionId, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class TrackingCodexAdapter : ICodexAdapter
    {
        public int SubmitCount { get; private set; }
        public AgentKind Kind => AgentKind.Codex;
        public Task<CodexAdapterSubmission> SubmitAsync(OrchestrationTask task, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default)
        { SubmitCount++; return Task.FromResult(new CodexAdapterSubmission("codex-1", task.Id)); }
        public async IAsyncEnumerable<CodexAdapterEvent> StreamEventsAsync(string executionId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        { await Task.CompletedTask; yield break; }
        public Task<CodexAdapterResult> CollectResultAsync(string executionId, CancellationToken ct = default) =>
            Task.FromResult(new CodexAdapterResult("completed", "codex-failover-ok", [], false, true));
    }

    private sealed class EmptyKnowledgeStore : IKnowledgeSearchStore
    {
        public Task<IReadOnlyList<KnowledgeSearchHit>> SearchAsync(SearchKnowledgeRequest query, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<KnowledgeSearchHit>>([]);
    }

    private sealed class MemoryConversationStore : IConversationStore
    {
        public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<ConversationTopic> EnsureTopicAsync(string id, Guid workspaceId, string projectId, string firstMessage, CancellationToken ct = default) =>
            Task.FromResult(new ConversationTopic(id, workspaceId, projectId, firstMessage, false, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
        public Task<IReadOnlyList<ConversationTopic>> ListTopicsAsync(Guid workspaceId, string projectId, bool includeArchived, string? query, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConversationTopic>>([]);
        public Task<ConversationTopic?> UpdateTopicAsync(string id, Guid workspaceId, string projectId, string? title, bool? archived, CancellationToken ct = default) => Task.FromResult<ConversationTopic?>(null);
        public Task<ConversationMessage> AppendMessageAsync(string conversationId, Guid workspaceId, string projectId, string role, string content, string? taskId, CancellationToken ct = default) =>
            Task.FromResult(new ConversationMessage(Guid.NewGuid().ToString("N"), conversationId, role, content, taskId, 1, DateTimeOffset.UtcNow));
        public Task<IReadOnlyList<ConversationMessage>> ListMessagesAsync(string conversationId, Guid workspaceId, string projectId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ConversationMessage>>([]);
    }
}
