namespace Brain.Application.Orchestration;
public sealed record OrchestrationTask(string Id, string Payload, TaskState State = TaskState.queued, int Attempts = 0, DateTimeOffset? LeaseUntil = null, string? WorkerId = null);
public interface ITaskQueue
{
    Task EnqueueAsync(OrchestrationTask task, CancellationToken ct = default);
    Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default);
    Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default);
    Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default);
    Task ReclaimExpiredAsync(CancellationToken ct = default);
    Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default);
}
