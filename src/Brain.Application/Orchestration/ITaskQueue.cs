namespace Brain.Application.Orchestration;
public sealed record OrchestrationTask
{
    public string Id { get; init; } = string.Empty;
    public string Payload { get; init; } = string.Empty;
    public TaskState State { get; init; } = TaskState.queued;
    public int Attempts { get; init; }
    public DateTimeOffset? LeaseUntil { get; init; }
    public string? WorkerId { get; init; }
    public Guid WorkspaceId { get; init; }
    public string? ProjectId { get; init; }
    public string? Report { get; init; }
    public IReadOnlyList<string>? EvidenceReferences { get; init; }
    public DateTimeOffset? CreatedAt { get; init; }

    [System.Text.Json.Serialization.JsonConstructor]
    public OrchestrationTask(string Id, string Payload, TaskState State = TaskState.queued, int Attempts = 0, DateTimeOffset? LeaseUntil = null, string? WorkerId = null, Guid WorkspaceId = default, string? ProjectId = null, string? Report = null, IReadOnlyList<string>? EvidenceReferences = null, DateTimeOffset? CreatedAt = null)
        => (this.Id, this.Payload, this.State, this.Attempts, this.LeaseUntil, this.WorkerId, this.WorkspaceId, this.ProjectId, this.Report, this.EvidenceReferences, this.CreatedAt) = (Id, Payload, State, Attempts, LeaseUntil, WorkerId, WorkspaceId, ProjectId, Report, EvidenceReferences, CreatedAt);

    public OrchestrationTask(string id, Guid workspaceId, string projectId, string payload, TaskState state)
        : this(id, payload, state, WorkspaceId: workspaceId, ProjectId: projectId) { }
}
public interface ITaskQueue
{
    Task EnqueueAsync(OrchestrationTask task, CancellationToken ct = default);
    Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default);
    Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default);
    Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default);
    Task SetResultAsync(string id, string workerId, string? report, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default) => Task.CompletedTask;
    Task<bool> ApprovePermissionAsync(string id, Guid workspaceId, string projectId, string permission, CancellationToken ct = default) => Task.FromResult(false);
    Task<bool> RetryAsync(string id, Guid workspaceId, string projectId, CancellationToken ct = default) => Task.FromResult(false);
    Task ReclaimExpiredAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default);
}
