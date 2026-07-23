using Brain.Application.Orchestration;
using Brain.Application.Projects;
using Brain.Application.Providers;
using Brain.Infrastructure.Orchestration;
using Brain.Worker.Agents;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class AgyProjectDispatchGuardTests
{
    [Fact]
    public async Task Project_A_and_B_resolve_to_their_own_mapped_directories()
    {
        var allowedRoot = CreateDirectory();
        var projectA = Directory.CreateDirectory(Path.Combine(allowedRoot, "ProjectA")).FullName;
        var projectB = Directory.CreateDirectory(Path.Combine(allowedRoot, "ProjectB")).FullName;
        try
        {
            var workspaceId = Guid.NewGuid();
            var mappings = new MappingStore(
                new(Guid.NewGuid(), workspaceId, LocalProjectMappingService.NormalizePath(projectA), "A", "project-a", DateTimeOffset.UtcNow),
                new(Guid.NewGuid(), workspaceId, LocalProjectMappingService.NormalizePath(projectB), "B", "project-b", DateTimeOffset.UtcNow));
            var resolver = new AgyProjectWorkspaceResolver(mappings, new AgyRunnerOptions { AllowedWorkspaceRoot = allowedRoot });

            Assert.Equal(Path.GetFullPath(projectA), await resolver.ResolveAsync(new("a", workspaceId, "project-a", "task", TaskState.queued), CancellationToken.None), ignoreCase: true);
            Assert.Equal(Path.GetFullPath(projectB), await resolver.ResolveAsync(new("b", workspaceId, "project-b", "task", TaskState.queued), CancellationToken.None), ignoreCase: true);
        }
        finally { Directory.Delete(allowedRoot, recursive: true); }
    }

    [Fact]
    public async Task Mapped_directory_outside_allowed_root_is_rejected()
    {
        var allowedRoot = CreateDirectory();
        var outsideRoot = CreateDirectory();
        try
        {
            var workspaceId = Guid.NewGuid();
            var mappings = new MappingStore(new LocalProjectMapping(Guid.NewGuid(), workspaceId, LocalProjectMappingService.NormalizePath(outsideRoot), "Outside", "outside", DateTimeOffset.UtcNow));
            var resolver = new AgyProjectWorkspaceResolver(mappings, new AgyRunnerOptions { AllowedWorkspaceRoot = allowedRoot });

            var error = await Assert.ThrowsAsync<AgyProjectWorkspaceUnavailableException>(() =>
                resolver.ResolveAsync(new("x", workspaceId, "outside", "task", TaskState.queued), CancellationToken.None));

            Assert.Equal("workspace_outside_allowed_root", error.Code);
        }
        finally
        {
            Directory.Delete(allowedRoot, recursive: true);
            Directory.Delete(outsideRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Project_scope_recovers_after_missing_mapping_is_registered()
    {
        var allowedRoot = CreateDirectory();
        try
        {
            var workspaceId = Guid.NewGuid();
            var mappings = new MappingStore();
            var resolver = new AgyProjectWorkspaceResolver(mappings, new AgyRunnerOptions { AllowedWorkspaceRoot = allowedRoot });
            var task = new OrchestrationTask("recovery", workspaceId, "project-recovery", "task", TaskState.queued);

            var blocked = await Assert.ThrowsAsync<AgyProjectWorkspaceUnavailableException>(() =>
                resolver.ResolveAsync(task, CancellationToken.None));
            Assert.Equal("workspace_mapping_missing", blocked.Code);

            mappings.Add(new LocalProjectMapping(
                Guid.NewGuid(), workspaceId, LocalProjectMappingService.NormalizePath(allowedRoot),
                "Recovery", "project-recovery", DateTimeOffset.UtcNow));

            Assert.Equal(Path.GetFullPath(allowedRoot), await resolver.ResolveAsync(task, CancellationToken.None), ignoreCase: true);
        }
        finally
        {
            Directory.Delete(allowedRoot, recursive: true);
        }
    }

    [Fact]
    public async Task Unavailable_pre_dispatch_guard_blocks_task_before_adapter_runs()
    {
        var queueFile = Path.Combine(Path.GetTempPath(), $"agy-guard-{Guid.NewGuid():N}.json");
        try
        {
            var workspaceId = Guid.NewGuid();
            var queue = new FileTaskQueue(queueFile);
            await queue.EnqueueAsync(new("guarded", workspaceId, "missing-project", "implement", TaskState.queued));
            var adapter = new TrackingAgyAdapter();
            var readiness = new AgyRunnerReadinessStore(new(true, true, true, AgyRunnerReadiness.RequiredModel, true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow));
            var allowedRoot = CreateDirectory();
            var resolver = new AgyProjectWorkspaceResolver(new MappingStore(), new AgyRunnerOptions { AllowedWorkspaceRoot = allowedRoot });
            var executor = new global::AgyTaskExecutor(adapter, null!, null!, queue, null!, NullLogger<global::AgyTaskExecutor>.Instance,
                new ConfigurationBuilder().Build(), null!, readiness, resolver);
            var worker = new global::Worker(queue, executor, NullLogger<global::Worker>.Instance);

            await worker.ProcessNextAsync(CancellationToken.None);

            var task = Assert.Single(await queue.SnapshotAsync());
            Assert.Equal(TaskState.blocked, task.State);
            Assert.Contains("workspace_mapping_missing", task.Report);
            Assert.Equal(0, adapter.StartCount);
            Directory.Delete(allowedRoot, recursive: true);
        }
        finally
        {
            if (File.Exists(queueFile)) File.Delete(queueFile);
        }
    }

    private static string CreateDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), $"agy-scope-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class MappingStore(params LocalProjectMapping[] initialMappings) : ILocalProjectMappingStore
    {
        private readonly List<LocalProjectMapping> _mappings = [.. initialMappings];
        public void Add(LocalProjectMapping mapping) => _mappings.Add(mapping);
        public Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default) =>
            Task.FromResult<LocalProjectMapping?>(_mappings.SingleOrDefault(x => x.WorkspaceId == workspaceId && (x.ProjectId.ToString("D").Equals(projectKey, StringComparison.OrdinalIgnoreCase) || x.Slug.Equals(projectKey, StringComparison.OrdinalIgnoreCase))));
    }

    private sealed class TrackingAgyAdapter : IAgyAdapter
    {
        public int StartCount { get; private set; }
        public AgentKind Kind => AgentKind.Agy;
        public IReadOnlyCollection<string> GetCapabilities() => [];
        public Task<AgyExecution> StartExecutionAsync(AgyExecutionRequest request, CancellationToken ct = default) { StartCount++; throw new InvalidOperationException("must not run"); }
        public async IAsyncEnumerable<AgyEvent> StreamEventsAsync(string executionId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default) { await Task.CompletedTask; yield break; }
        public Task CancelExecutionAsync(string executionId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyCollection<AgyArtifact>> CollectArtifactsAsync(string executionId, CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<AgyArtifact>>([]);
        public Task ReportHeartbeatAsync(string executionId, CancellationToken ct = default) => Task.CompletedTask;
        public Task<AgyExecutionStatus> GetStatusAsync(string executionId, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
