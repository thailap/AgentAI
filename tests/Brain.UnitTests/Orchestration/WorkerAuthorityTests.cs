using Brain.Application.Orchestration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class WorkerAuthorityTests
{
    [Fact]
    public async Task Completed_agy_execution_stays_waiting_for_codex_review()
    {
        var queue = new RecordingQueue(new OrchestrationTask("task-1", "payload"));
        var worker = new global::Worker(queue, new CompletedExecutor(), NullLogger<global::Worker>.Instance, TimeSpan.FromMinutes(2), TimeSpan.FromMilliseconds(5));

        await worker.ProcessNextAsync(CancellationToken.None);

        Assert.Equal(TaskState.waiting_codex, queue.Current.State);
        Assert.DoesNotContain(TaskState.passed, queue.States);
    }

    [Fact]
    public async Task Worker_persists_heartbeat_while_agy_execution_is_still_running()
    {
        var queue = new RecordingQueue(new OrchestrationTask("task-2", "payload"));
        var executor = new BlockingExecutor();
        var worker = new global::Worker(queue, executor, NullLogger<global::Worker>.Instance, TimeSpan.FromMinutes(2), TimeSpan.FromMilliseconds(5));

        var processing = worker.ProcessNextAsync(CancellationToken.None);
        await executor.Started.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await Task.Delay(30);
        executor.Release();
        await processing;

        Assert.True(queue.HeartbeatCount > 0);
    }

    [Fact]
    public async Task Worker_persists_the_failure_reason_before_entering_a_fix_cycle()
    {
        var queue = new RecordingQueue(new OrchestrationTask("task-failed", "payload"));
        var worker = new global::Worker(queue, new FailingExecutor(), NullLogger<global::Worker>.Instance);

        await worker.ProcessNextAsync(CancellationToken.None);

        Assert.Equal(TaskState.fixing, queue.Current.State);
        Assert.Contains("worker-error=simulated provider failure", queue.Current.Report);
    }

    private sealed class CompletedExecutor : ITaskExecutor
    {
        public Task ExecuteAsync(OrchestrationTask task, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class BlockingExecutor : ITaskExecutor
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task ExecuteAsync(OrchestrationTask task, CancellationToken ct) { Started.TrySetResult(); await _release.Task.WaitAsync(ct); }
        public void Release() => _release.TrySetResult();
    }

    private sealed class FailingExecutor : ITaskExecutor
    {
        public Task ExecuteAsync(OrchestrationTask task, CancellationToken ct) => throw new InvalidOperationException("simulated provider failure");
    }

    private sealed class RecordingQueue(OrchestrationTask task) : ITaskQueue
    {
        public OrchestrationTask Current { get; private set; } = task;
        public List<TaskState> States { get; } = [];
        public int HeartbeatCount { get; private set; }
        public Task EnqueueAsync(OrchestrationTask item, CancellationToken ct = default) => System.Threading.Tasks.Task.CompletedTask;
        public Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default)
        {
            if (Current.State != TaskState.queued) return System.Threading.Tasks.Task.FromResult<OrchestrationTask?>(null);
            Current = Current with { State = TaskState.leased, WorkerId = workerId, LeaseUntil = DateTimeOffset.UtcNow + lease };
            return System.Threading.Tasks.Task.FromResult<OrchestrationTask?>(Current);
        }
        public Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default) { HeartbeatCount++; Current = Current with { LeaseUntil = DateTimeOffset.UtcNow + lease }; return System.Threading.Tasks.Task.CompletedTask; }
        public Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default) { States.Add(state); Current = Current with { State = state }; return System.Threading.Tasks.Task.CompletedTask; }
        public Task SetResultAsync(string id, string workerId, string? report, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default) { Current = Current with { Report = report, EvidenceReferences = evidenceReferences.ToArray() }; return System.Threading.Tasks.Task.CompletedTask; }
        public Task ReclaimExpiredAsync(CancellationToken ct = default) => System.Threading.Tasks.Task.CompletedTask;
        public Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default) => System.Threading.Tasks.Task.FromResult<IReadOnlyList<OrchestrationTask>>([Current]);
    }
}
