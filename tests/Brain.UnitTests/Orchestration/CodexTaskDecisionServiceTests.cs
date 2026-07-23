using Brain.Application.Audit;
using Brain.Application.Orchestration;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class CodexTaskDecisionServiceTests
{
    [Fact]
    public async Task Codex_approval_transitions_only_waiting_task_and_writes_scoped_audit()
    {
        var workspaceId = Guid.NewGuid();
        var projectId = Guid.NewGuid().ToString();
        var queue = new DecisionQueue(new OrchestrationTask("task-1", "payload", TaskState.waiting_codex, WorkerId: "worker-1", WorkspaceId: workspaceId, ProjectId: projectId));
        var audit = new RecordingAuditWriter();
        var service = new CodexTaskDecisionService(queue, audit);
        var request = new CodexTaskDecisionRequest("task-1", TaskDecision.Approve, new ClientId(Guid.NewGuid()), new WorkspaceId(workspaceId), projectId, "corr-123");

        var result = await service.DecideAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(TaskState.passed, queue.Current.State);
        Assert.Single(audit.Events);
        Assert.Equal("orchestration.task.approved", audit.Events[0].Action);
        Assert.Equal("corr-123", audit.Events[0].CorrelationId);
    }

    [Fact]
    public async Task Approval_fails_closed_when_task_is_not_waiting_for_codex()
    {
        var workspaceId = Guid.NewGuid(); var projectId = Guid.NewGuid().ToString();
        var queue = new DecisionQueue(new OrchestrationTask("task-2", "payload", TaskState.implementing, WorkerId: "worker-1", WorkspaceId: workspaceId, ProjectId: projectId));
        var service = new CodexTaskDecisionService(queue, new RecordingAuditWriter());
        var request = new CodexTaskDecisionRequest("task-2", TaskDecision.Approve, new ClientId(Guid.NewGuid()), new WorkspaceId(workspaceId), projectId, "corr-456");

        var result = await service.DecideAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("task_not_waiting_codex", result.Error?.Code);
        Assert.Equal(TaskState.implementing, queue.Current.State);
    }

    [Fact]
    public async Task Approval_rejects_workspace_or_project_scope_spoofing()
    {
        var queue = new DecisionQueue(new OrchestrationTask("task-scope", "payload", TaskState.waiting_codex, WorkerId: "worker-1", WorkspaceId: Guid.NewGuid(), ProjectId: "project-a"));
        var service = new CodexTaskDecisionService(queue, new RecordingAuditWriter());
        var request = new CodexTaskDecisionRequest("task-scope", TaskDecision.Approve, new ClientId(Guid.NewGuid()), new WorkspaceId(Guid.NewGuid()), "project-b", "corr-scope");

        var result = await service.DecideAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("task_scope_mismatch", result.Error?.Code);
        Assert.Equal(TaskState.waiting_codex, queue.Current.State);
    }

    [Fact]
    public async Task Approval_fails_closed_and_skips_audit_when_queue_does_not_confirm_transition()
    {
        var workspaceId = Guid.NewGuid(); var projectId = Guid.NewGuid().ToString();
        var queue = new DecisionQueue(new OrchestrationTask("task-3", "payload", TaskState.waiting_codex, WorkerId: "worker-1", WorkspaceId: workspaceId, ProjectId: projectId)) { IgnoreStateChanges = true };
        var audit = new RecordingAuditWriter();
        var service = new CodexTaskDecisionService(queue, audit);
        var request = new CodexTaskDecisionRequest("task-3", TaskDecision.Approve, new ClientId(Guid.NewGuid()), new WorkspaceId(workspaceId), projectId, "corr-789");

        var result = await service.DecideAsync(request);

        Assert.False(result.IsSuccess);
        Assert.Equal("codex_decision_conflict", result.Error?.Code);
        Assert.Empty(audit.Events);
    }

    [Fact]
    public async Task Codex_rejection_enters_fixing_until_retry_budget_is_exhausted()
    {
        var workspaceId = Guid.NewGuid(); var projectId = Guid.NewGuid().ToString();
        var queue = new DecisionQueue(new OrchestrationTask("task-fix", "payload", TaskState.waiting_codex, Attempts: 0, WorkerId: "worker-1", WorkspaceId: workspaceId, ProjectId: projectId));
        var audit = new RecordingAuditWriter();
        var service = new CodexTaskDecisionService(queue, audit);
        var request = new CodexTaskDecisionRequest("task-fix", TaskDecision.Reject, new ClientId(Guid.NewGuid()), new WorkspaceId(workspaceId), projectId, "corr-fix", "test failed");

        var result = await service.DecideAsync(request);

        Assert.True(result.IsSuccess);
        Assert.Equal(TaskState.fixing, queue.Current.State);
        Assert.Equal("orchestration.task.rejected", audit.Events[0].Action);
    }

    private sealed class DecisionQueue(OrchestrationTask task) : ITaskQueue
    {
        public OrchestrationTask Current { get; private set; } = task;
        public bool IgnoreStateChanges { get; init; }
        public Task EnqueueAsync(OrchestrationTask item, CancellationToken ct = default) => Task.CompletedTask;
        public Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default) => Task.FromResult<OrchestrationTask?>(null);
        public Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default) => Task.CompletedTask;
        public Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default) { if (!IgnoreStateChanges) Current = Current with { State = state }; return Task.CompletedTask; }
        public Task ReclaimExpiredAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OrchestrationTask>>([Current]);
    }

    private sealed class RecordingAuditWriter : IAuditWriter
    {
        public List<AuditEvent> Events { get; } = [];
        public Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default) { Events.Add(auditEvent); return Task.CompletedTask; }
    }
}
