using Brain.Application.Orchestration;
using Brain.Infrastructure.Orchestration;
using Brain.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text;
using Xunit;

namespace Brain.IntegrationTests.Orchestration;

[Collection("Postgres")]
public sealed class PostgresTaskQueueTests
{
    [Fact]
    public async Task Enqueue_is_idempotent_by_task_id_and_survives_a_new_queue_instance()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var task = new OrchestrationTask("durable-1", "payload", WorkspaceId: Guid.NewGuid(), ProjectId: Guid.NewGuid().ToString());

        var first = new PostgresTaskQueue(options);
        await first.EnqueueAsync(task);
        await first.EnqueueAsync(task);

        var afterRestart = new PostgresTaskQueue(options);
        var snapshot = await afterRestart.SnapshotAsync();

        Assert.Single(snapshot);
        Assert.Equal(task.Id, snapshot[0].Id);
        Assert.Equal(TaskState.queued, snapshot[0].State);
    }

    [Fact]
    public async Task Expired_lease_is_reclaimed_with_incremented_attempt_count()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var queue = new PostgresTaskQueue(options);
        await queue.EnqueueAsync(new("durable-2", "payload", WorkspaceId: Guid.NewGuid(), ProjectId: Guid.NewGuid().ToString()));
        await queue.LeaseAsync("worker-a", TimeSpan.FromMilliseconds(-1));

        await queue.ReclaimExpiredAsync();
        var snapshot = await queue.SnapshotAsync();

        var reclaimed = Assert.Single(snapshot, x => x.Id == "durable-2");
        Assert.Equal(TaskState.queued, reclaimed.State);
        Assert.Equal(1, reclaimed.Attempts);
        Assert.Null(reclaimed.WorkerId);
    }

    [Fact]
    public async Task Durable_task_persists_workspace_and_project_scope()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var workspaceId = Guid.NewGuid();
        var projectId = Guid.NewGuid().ToString();
        var queue = new PostgresTaskQueue(options);
        await queue.EnqueueAsync(new("durable-3", "payload", WorkspaceId: workspaceId, ProjectId: projectId));

        var persisted = Assert.Single(await new PostgresTaskQueue(options).SnapshotAsync());

        Assert.Equal(workspaceId, persisted.WorkspaceId);
        Assert.Equal(projectId, persisted.ProjectId);
    }

    [Fact]
    public async Task Queue_rejects_missing_scope_before_persistence()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var queue = new PostgresTaskQueue(options);

        await Assert.ThrowsAsync<ArgumentException>(() => queue.EnqueueAsync(new("durable-4", "payload")));

        Assert.Empty(await queue.SnapshotAsync());
    }

    [Fact]
    public async Task Worker_result_and_evidence_are_retrievable_after_persistence()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var workspaceId = Guid.NewGuid();
        var queue = new PostgresTaskQueue(options);
        await queue.EnqueueAsync(new("durable-result", "conversation:c-1:hello", WorkspaceId: workspaceId, ProjectId: "astra"));
        var leased = await queue.LeaseAsync("worker-smoke", TimeSpan.FromMinutes(1));

        Assert.NotNull(leased);
        await queue.SetResultAsync(leased!.Id, "worker-smoke", "Codex report", ["evidence/report.md"]);
        await queue.SetStateAsync(leased.Id, "worker-smoke", TaskState.waiting_codex);

        var persisted = Assert.Single(await queue.SnapshotAsync());
        Assert.Equal("Codex report", persisted.Report);
        Assert.Equal(["evidence/report.md"], persisted.EvidenceReferences);
        Assert.Equal(TaskState.waiting_codex, persisted.State);
    }

    [Fact]
    public async Task PostgresTaskQueue_supports_multi_worker_slot_ownership()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var queue = new PostgresTaskQueue(options);
        await queue.EnqueueAsync(new("task-mw-pg", "payload", WorkspaceId: Guid.NewGuid(), ProjectId: "astra"));
        var leased = await queue.LeaseAsync("MACHINE:1", TimeSpan.FromMinutes(1));
        Assert.NotNull(leased);
        Assert.Equal("MACHINE:1", leased!.WorkerId);

        await queue.SetResultAsync("task-mw-pg", "MACHINE", "report", ["ev1"]);
        await queue.SetStateAsync("task-mw-pg", "MACHINE:1", TaskState.passed);

        var snap = await queue.SnapshotAsync();
        Assert.Equal("report", snap[0].Report);
        Assert.Equal(TaskState.passed, snap[0].State);
    }

    [Fact]
    public async Task Persisted_task_payload_and_report_are_mojibake_repaired()
    {
        var options = CreateOptions();
        await ResetAsync(options);
        var queue = new PostgresTaskQueue(options);
        var workspaceId = Guid.NewGuid();
        var projectId = "astra";

        var mojibakePayload = EncodeToLatin1Utf8("Fix lỗi tiếng Việt trong payload");
        var mojibakeReport = EncodeToLatin1Utf8("Kết quả đang chờ xử lý và đánh giá.");

        await queue.EnqueueAsync(new("durable-encoding", mojibakePayload, WorkspaceId: workspaceId, ProjectId: projectId));
        var leased = await queue.LeaseAsync("worker-smoke", TimeSpan.FromMinutes(1));
        Assert.NotNull(leased);

        await queue.SetResultAsync(leased!.Id, "worker-smoke", mojibakeReport, []);

        var persisted = Assert.Single(await queue.SnapshotAsync(), t => t.Id == "durable-encoding");
        Assert.Equal("Fix lỗi tiếng Việt trong payload", persisted.Payload);
        Assert.Equal("Kết quả đang chờ xử lý và đánh giá.", persisted.Report);
    }

    private static string EncodeToLatin1Utf8(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        return Encoding.GetEncoding(28591).GetString(bytes);
    }

    private static DbContextOptions<BrainDbContext> CreateOptions()
    {
        var connection = Environment.GetEnvironmentVariable("BRAIN_TEST_DB") ?? "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";
        return new DbContextOptionsBuilder<BrainDbContext>().UseNpgsql(connection).Options;
    }

    private static async Task ResetAsync(DbContextOptions<BrainDbContext> options)
    {
        await using var db = new BrainDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var queue = new PostgresTaskQueue(options);
        await queue.InitializeAsync();
        await db.Database.ExecuteSqlRawAsync("TRUNCATE TABLE orchestration_tasks;");
    }
}
