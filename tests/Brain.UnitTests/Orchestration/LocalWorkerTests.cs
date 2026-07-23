using Brain.Application.Orchestration; using Brain.Infrastructure.Orchestration; using Xunit;
namespace Brain.UnitTests.Orchestration;
public class LocalWorkerTests
{
 [Fact] public async Task Persists_and_reclaims_expired_lease(){var f=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");var q=new FileTaskQueue(f);await q.EnqueueAsync(new("a","x"));var t=await q.LeaseAsync("w",TimeSpan.FromMilliseconds(-1));Assert.Equal(TaskState.leased,t!.State);await q.ReclaimExpiredAsync();Assert.Equal(TaskState.queued,(await q.SnapshotAsync())[0].State);File.Delete(f);}
 [Fact]
 public async Task FileTaskQueue_supports_multi_worker_slot_ownership()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("task-mw", "payload"));
         var leased = await q.LeaseAsync("MACHINE:1", TimeSpan.FromMinutes(1));
         Assert.NotNull(leased);
         Assert.Equal("MACHINE:1", leased!.WorkerId);

         await q.SetResultAsync("task-mw", "MACHINE", "report", ["ev1"]);
         await q.SetStateAsync("task-mw", "MACHINE:1", TaskState.passed);

         var snap = await q.SnapshotAsync();
         Assert.Equal("report", snap[0].Report);
         Assert.Equal(TaskState.passed, snap[0].State);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_supports_custom_worker_id_prefix_in_multi_worker_runtime()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("task-mw-custom", "payload"));
         var leased = await q.LeaseAsync("custom-pod:1", TimeSpan.FromMinutes(1));
         Assert.NotNull(leased);
         Assert.Equal("custom-pod:1", leased!.WorkerId);

         await q.SetResultAsync("task-mw-custom", "custom-pod", "report-custom", ["ev-custom"]);
         await q.SetStateAsync("task-mw-custom", "custom-pod:1", TaskState.passed);

         var snap = await q.SnapshotAsync();
         Assert.Equal("report-custom", snap[0].Report);
         Assert.Equal(TaskState.passed, snap[0].State);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_supports_multi_worker_slot_dispatching()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("t1", "payload-1"));
         await q.EnqueueAsync(new("t2", "payload-2"));

         var options = new global::WorkerOptions { Concurrency = 2, WorkerId = "cluster-node" };
         var executor = new TestExecutor();
         var worker = new global::Worker(q, executor, Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         Assert.Equal(2, worker.Concurrency);
         Assert.Equal("cluster-node", worker.WorkerIdPrefix);

         var processedSlot0 = await worker.ProcessNextSlotAsync(0, CancellationToken.None);
         var processedSlot1 = await worker.ProcessNextSlotAsync(1, CancellationToken.None);

         Assert.True(processedSlot0);
         Assert.True(processedSlot1);

         var snap = await q.SnapshotAsync();
         Assert.Equal(2, snap.Count);
         var t1 = snap.Single(x => x.Id == "t1");
         var t2 = snap.Single(x => x.Id == "t2");

         Assert.Equal("cluster-node:1", t1.WorkerId);
         Assert.Equal("cluster-node:2", t2.WorkerId);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public void Worker_GetSlotWorkerId_returns_formatted_and_clamped_worker_ids()
 {
     var q = new FileTaskQueue(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
     var optionsSingle = new global::WorkerOptions { Concurrency = 1, WorkerId = "single-pod" };
     var workerSingle = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: optionsSingle);

     Assert.Equal("single-pod", workerSingle.GetSlotWorkerId(0));
     Assert.Equal("single-pod", workerSingle.GetSlotWorkerId(5));

     var optionsMulti = new global::WorkerOptions { Concurrency = 4, WorkerId = "multi-pod" };
     var workerMulti = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: optionsMulti);

     Assert.Equal("multi-pod:1", workerMulti.GetSlotWorkerId(0));
     Assert.Equal("multi-pod:2", workerMulti.GetSlotWorkerId(1));
     Assert.Equal("multi-pod:4", workerMulti.GetSlotWorkerId(3));
     Assert.Equal("multi-pod:4", workerMulti.GetSlotWorkerId(10));
     Assert.Equal("multi-pod:1", workerMulti.GetSlotWorkerId(-5));
 }

 [Fact]
 public async Task Worker_supports_parallel_multi_worker_slot_execution()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         for (int i = 1; i <= 4; i++)
         {
             await q.EnqueueAsync(new($"p-task-{i}", $"payload-{i}"));
         }

         var options = new global::WorkerOptions { Concurrency = 4, WorkerId = "parallel-node" };
         var worker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         var tasks = Enumerable.Range(0, 4).Select(slot => worker.ProcessNextSlotAsync(slot, CancellationToken.None));
         var results = await Task.WhenAll(tasks);

         Assert.All(results, Assert.True);

         var snap = await q.SnapshotAsync();
         Assert.Equal(4, snap.Count);
         for (int i = 1; i <= 4; i++)
         {
             var task = snap.Single(x => x.Id == $"p-task-{i}");
             Assert.StartsWith("parallel-node:", task.WorkerId);
         }
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task FileTaskQueue_enforces_slot_level_isolation_between_workers()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("iso-task", "payload"));

         var leased = await q.LeaseAsync("worker-pod:1", TimeSpan.FromMinutes(1));
         Assert.NotNull(leased);
         Assert.Equal("worker-pod:1", leased!.WorkerId);

         await q.SetStateAsync("iso-task", "worker-pod:2", TaskState.passed);

         var snap = await q.SnapshotAsync();
         Assert.Equal(TaskState.leased, snap[0].State);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public void Worker_GetAllSlotWorkerIds_returns_all_configured_slot_ids()
 {
     var q = new FileTaskQueue(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
     var multiOptions = new global::WorkerOptions { Concurrency = 4, WorkerId = "cluster-pod" };
     var multiWorker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: multiOptions);

     var ids = multiWorker.GetAllSlotWorkerIds();
     Assert.Equal(4, ids.Count);
     Assert.Equal(new[] { "cluster-pod:1", "cluster-pod:2", "cluster-pod:3", "cluster-pod:4" }, ids);

     var singleOptions = new global::WorkerOptions { Concurrency = 1, WorkerId = "single-node" };
     var singleWorker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: singleOptions);
     Assert.Equal(new[] { "single-node" }, singleWorker.GetAllSlotWorkerIds());
 }

 [Fact]
 public async Task Worker_tracks_multi_worker_slot_runtime_status_and_processed_count()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("t-slot0-1", "p1"));
         await q.EnqueueAsync(new("t-slot0-2", "p2"));
         await q.EnqueueAsync(new("t-slot1-1", "p3"));

         var options = new global::WorkerOptions { Concurrency = 2, WorkerId = "stat-node" };
         var worker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         var initialStatuses = worker.GetRuntimeSlotStatuses();
         Assert.Equal(2, initialStatuses.Count);
         Assert.All(initialStatuses, s => { Assert.False(s.IsBusy); Assert.Null(s.CurrentTaskId); Assert.Equal(0, s.ProcessedCount); });

         await worker.ProcessNextSlotAsync(0, CancellationToken.None);
         await worker.ProcessNextSlotAsync(0, CancellationToken.None);
         await worker.ProcessNextSlotAsync(1, CancellationToken.None);

         var slot0Status = worker.GetSlotStatus(0);
         var slot1Status = worker.GetSlotStatus(1);

         Assert.Equal("stat-node:1", slot0Status.WorkerId);
         Assert.Equal(2, slot0Status.ProcessedCount);
         Assert.False(slot0Status.IsBusy);

         Assert.Equal("stat-node:2", slot1Status.WorkerId);
         Assert.Equal(1, slot1Status.ProcessedCount);
         Assert.False(slot1Status.IsBusy);

         Assert.Equal(3, worker.TotalProcessedTasks);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_tracks_busy_state_and_active_task_id_during_slot_execution()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("active-task-99", "payload"));

         var blockingExecutor = new BlockingTestExecutor();
         var options = new global::WorkerOptions { Concurrency = 2, WorkerId = "active-node" };
         var worker = new global::Worker(q, blockingExecutor, Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         var processing = worker.ProcessNextSlotAsync(1, CancellationToken.None);
         await blockingExecutor.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

         var busyStatus = worker.GetSlotStatus(1);
         Assert.True(busyStatus.IsBusy);
         Assert.Equal("active-task-99", busyStatus.CurrentTaskId);
         Assert.Equal("active-node:2", busyStatus.WorkerId);

         blockingExecutor.Release();
         await processing;

         var completedStatus = worker.GetSlotStatus(1);
         Assert.False(completedStatus.IsBusy);
         Assert.Null(completedStatus.CurrentTaskId);
         Assert.Equal(1, completedStatus.ProcessedCount);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_tracks_multi_worker_slot_failed_counts_and_active_timestamp()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("fail-task-1", "payload"));
         await q.EnqueueAsync(new("success-task-2", "payload"));

         var failingExecutor = new FailingTestExecutor("fail-task-1");
         var options = new global::WorkerOptions { Concurrency = 2, WorkerId = "metric-node" };
         var worker = new global::Worker(q, failingExecutor, Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         await worker.ProcessNextSlotAsync(0, CancellationToken.None);
         await worker.ProcessNextSlotAsync(1, CancellationToken.None);

         var slot0 = worker.GetSlotStatus(0);
         var slot1 = worker.GetSlotStatus(1);

         Assert.Equal(1, slot0.FailedCount);
         Assert.Equal(1, slot0.ProcessedCount);
         Assert.Null(slot0.CurrentTaskStartedAtUtc);

         Assert.Equal(0, slot1.FailedCount);
         Assert.Equal(1, slot1.ProcessedCount);

         Assert.Equal(2, worker.TotalProcessedTasks);
         Assert.Equal(1, worker.TotalFailedTasks);
         Assert.Equal(1, worker.TotalSucceededTasks);
         Assert.Equal(0, worker.ActiveSlotCount);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_provides_aggregate_runtime_metrics_for_multi_worker()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("active-task-1", "payload"));

         var blockingExecutor = new BlockingTestExecutor();
         var options = new global::WorkerOptions { Concurrency = 3, WorkerId = "agg-node" };
         var worker = new global::Worker(q, blockingExecutor, Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         var beforeStart = DateTimeOffset.UtcNow;
         var processing = worker.ProcessNextSlotAsync(0, CancellationToken.None);
         await blockingExecutor.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));

         var statusSlot0 = worker.GetSlotStatus(0);
         Assert.True(statusSlot0.IsBusy);
         Assert.NotNull(statusSlot0.CurrentTaskStartedAtUtc);
         Assert.True(statusSlot0.CurrentTaskStartedAtUtc >= beforeStart);
         Assert.Equal(1, worker.ActiveSlotCount);

         blockingExecutor.Release();
         await processing;

         Assert.Equal(0, worker.ActiveSlotCount);
         Assert.Equal(1, worker.TotalSucceededTasks);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_tracks_last_completed_task_and_timestamp_for_multi_worker_slots()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("completed-task-101", "payload"));

         var options = new global::WorkerOptions { Concurrency = 2, WorkerId = "history-node" };
         var worker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         var beforeExecution = DateTimeOffset.UtcNow;
         await worker.ProcessNextSlotAsync(0, CancellationToken.None);

         var slot0 = worker.GetSlotStatus(0);
         Assert.False(slot0.IsBusy);
         Assert.Equal("completed-task-101", slot0.LastCompletedTaskId);
         Assert.NotNull(slot0.LastCompletedAtUtc);
         Assert.True(slot0.LastCompletedAtUtc >= beforeExecution);

         var slot1 = worker.GetSlotStatus(1);
         Assert.Null(slot1.LastCompletedTaskId);
         Assert.Null(slot1.LastCompletedAtUtc);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 [Fact]
 public async Task Worker_provides_comprehensive_runtime_summary_for_multi_worker()
 {
     var f = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
     try
     {
         var q = new FileTaskQueue(f);
         await q.EnqueueAsync(new("task-sum-1", "payload"));
         await q.EnqueueAsync(new("task-sum-2", "payload"));

         var options = new global::WorkerOptions { Concurrency = 4, WorkerId = "summary-node" };
         var worker = new global::Worker(q, new TestExecutor(), Microsoft.Extensions.Logging.Abstractions.NullLogger<global::Worker>.Instance, options: options);

         await worker.ProcessNextSlotAsync(0, CancellationToken.None);
         await worker.ProcessNextSlotAsync(1, CancellationToken.None);

         var summary = worker.GetRuntimeSummary();
         Assert.Equal("summary-node", summary.WorkerIdPrefix);
         Assert.Equal(4, summary.Concurrency);
         Assert.Equal(0, summary.ActiveSlotCount);
         Assert.Equal(4, summary.IdleSlotCount);
         Assert.Equal(2, summary.TotalProcessedTasks);
         Assert.Equal(2, summary.TotalSucceededTasks);
         Assert.Equal(0, summary.TotalFailedTasks);
         Assert.Equal(4, summary.Slots.Count);
         Assert.Equal("task-sum-1", summary.Slots[0].LastCompletedTaskId);
         Assert.Equal("task-sum-2", summary.Slots[1].LastCompletedTaskId);
     }
     finally
     {
         if (File.Exists(f)) File.Delete(f);
     }
 }

 private sealed class TestExecutor : ITaskExecutor
 {
     public Task ExecuteAsync(OrchestrationTask task, CancellationToken ct) => Task.CompletedTask;
 }

 private sealed class FailingTestExecutor(string failTaskId) : ITaskExecutor
 {
     public Task ExecuteAsync(OrchestrationTask task, CancellationToken ct)
     {
         if (task.Id == failTaskId) throw new InvalidOperationException("Simulated task failure");
         return Task.CompletedTask;
     }
 }

 private sealed class BlockingTestExecutor : ITaskExecutor
 {
     private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
     public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
     public async Task ExecuteAsync(OrchestrationTask task, CancellationToken ct) { Started.TrySetResult(); await _release.Task.WaitAsync(ct); }
     public void Release() => _release.TrySetResult();
 }
}
