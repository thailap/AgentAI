using Brain.Application.Orchestration;
using Brain.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Brain.Infrastructure.Orchestration;

public sealed class PostgresTaskQueue(DbContextOptions<BrainDbContext> options) : ITaskQueue
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE IF NOT EXISTS orchestration_tasks (\"Id\" character varying(200) PRIMARY KEY, \"Payload\" text NOT NULL, \"State\" character varying(40) NOT NULL, \"Attempts\" integer NOT NULL, \"LeaseUntil\" timestamp with time zone NULL, \"WorkerId\" text NULL, \"WorkspaceId\" uuid NOT NULL, \"ProjectId\" character varying(200) NOT NULL, \"Report\" text NULL, \"EvidenceReferencesJson\" text NULL, \"CreatedAt\" timestamp with time zone NOT NULL);", ct);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE orchestration_tasks ADD COLUMN IF NOT EXISTS \"WorkspaceId\" uuid NULL; ALTER TABLE orchestration_tasks ADD COLUMN IF NOT EXISTS \"ProjectId\" character varying(200) NULL;", ct);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE orchestration_tasks ADD COLUMN IF NOT EXISTS \"Report\" text NULL; ALTER TABLE orchestration_tasks ADD COLUMN IF NOT EXISTS \"EvidenceReferencesJson\" text NULL; ALTER TABLE orchestration_tasks ADD COLUMN IF NOT EXISTS \"CreatedAt\" timestamp with time zone NULL; UPDATE orchestration_tasks SET \"CreatedAt\" = NOW() WHERE \"CreatedAt\" IS NULL; ALTER TABLE orchestration_tasks ALTER COLUMN \"CreatedAt\" SET NOT NULL;", ct);
        // Conversation responses are terminal once a provider report is persisted.
        // Normalize legacy rows created before the worker state-transition fix.
        await db.Database.ExecuteSqlRawAsync("UPDATE orchestration_tasks SET \"State\" = 'passed', \"LeaseUntil\" = NULL, \"WorkerId\" = NULL WHERE \"Payload\" LIKE 'conversation:%' AND \"Report\" IS NOT NULL AND \"State\" = 'waiting_codex';", ct);
        await db.Database.ExecuteSqlRawAsync("DO $$ BEGIN IF EXISTS (SELECT 1 FROM orchestration_tasks WHERE \"WorkspaceId\" IS NULL OR \"ProjectId\" IS NULL OR \"ProjectId\" = '') THEN RAISE EXCEPTION 'orchestration_tasks contains legacy rows without scope'; END IF; END $$; ALTER TABLE orchestration_tasks ALTER COLUMN \"WorkspaceId\" SET NOT NULL; ALTER TABLE orchestration_tasks ALTER COLUMN \"ProjectId\" SET NOT NULL;", ct);
        await db.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS ix_orchestration_tasks_state_lease_until ON orchestration_tasks (\"State\", \"LeaseUntil\");", ct);
    }

    public async Task EnqueueAsync(OrchestrationTask task, CancellationToken ct = default)
    {
        if (task.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(task.ProjectId)) throw new ArgumentException("Task workspace and project scope are required.", nameof(task));
        await using var db = new BrainDbContext(options);
        if (await db.OrchestrationTasks.AnyAsync(x => x.Id == task.Id, ct)) return;
        var normalizedTask = task with
        {
            Payload = TextSanitizer.RepairMojibake(task.Payload) ?? task.Payload,
            Report = TextSanitizer.RepairMojibake(task.Report),
            EvidenceReferences = task.EvidenceReferences
        };
        db.OrchestrationTasks.Add(DurableOrchestrationTask.From(normalizedTask with { State = TaskState.queued, Attempts = 0, LeaseUntil = null, WorkerId = null }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { }
    }

    public async Task<OrchestrationTask?> LeaseAsync(string workerId, TimeSpan lease, CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var item = await db.OrchestrationTasks
            .FromSqlInterpolated($"SELECT * FROM orchestration_tasks WHERE \"State\" = {"queued"} ORDER BY \"Id\" FOR UPDATE SKIP LOCKED LIMIT 1")
            .SingleOrDefaultAsync(ct);
        if (item is null) return null;
        item.State = TaskState.leased;
        item.WorkerId = workerId;
        item.LeaseUntil = DateTimeOffset.UtcNow + lease;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return item.ToContract();
    }

    public Task HeartbeatAsync(string id, string workerId, TimeSpan lease, CancellationToken ct = default) => UpdateOwnedAsync(id, workerId, task => task.LeaseUntil = DateTimeOffset.UtcNow + lease, ct);

    public Task SetStateAsync(string id, string workerId, TaskState state, CancellationToken ct = default) => UpdateOwnedAsync(id, workerId, task =>
    {
        task.State = state;
        if (state is TaskState.passed or TaskState.blocked) task.LeaseUntil = null;
    }, ct);

    public Task SetResultAsync(string id, string workerId, string? report, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default) => UpdateOwnedAsync(id, workerId, task =>
    {
        task.Report = TextSanitizer.RepairMojibake(report);
        task.EvidenceReferencesJson = System.Text.Json.JsonSerializer.Serialize(evidenceReferences);
    }, ct);

    public async Task<bool> ApprovePermissionAsync(string id, Guid workspaceId, string projectId, string permission, CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        var task = await db.OrchestrationTasks.SingleOrDefaultAsync(x => x.Id == id && x.WorkspaceId == workspaceId && x.ProjectId == projectId &&
            (x.State == TaskState.blocked || x.State == TaskState.fixing || x.State == TaskState.implementing || x.State == TaskState.waiting_codex || x.State == TaskState.leased), ct);
        if (task is null) return false;
        var approved = $"permission-approved:{permission}";
        if (!task.Payload.Contains(approved, StringComparison.OrdinalIgnoreCase))
        {
            task.Payload += $"\n{approved}";
        }
        task.Payload = TextSanitizer.RepairMojibake(task.Payload) ?? task.Payload;
        task.State = TaskState.queued; task.WorkerId = null; task.LeaseUntil = null;
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task<bool> RetryAsync(string id, Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        var task = await db.OrchestrationTasks.SingleOrDefaultAsync(x => x.Id == id && x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.State == TaskState.blocked, ct);
        if (task is null) return false;
        task.State = TaskState.queued; task.WorkerId = null; task.LeaseUntil = null; task.Report = null;
        await db.SaveChangesAsync(ct); return true;
    }

    public async Task ReclaimExpiredAsync(CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        var now = DateTimeOffset.UtcNow;
        var tasks = await db.OrchestrationTasks.Where(x => x.LeaseUntil < now && (x.State == TaskState.leased || x.State == TaskState.implementing || x.State == TaskState.self_review || x.State == TaskState.fixing)).ToListAsync(ct);
        foreach (var task in tasks)
        {
            task.State = TaskState.queued;
            task.WorkerId = null;
            task.LeaseUntil = null;
            task.Attempts++;
        }
        if (tasks.Count > 0) await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<OrchestrationTask>> SnapshotAsync(CancellationToken ct = default)
    {
        await using var db = new BrainDbContext(options);
        return await db.OrchestrationTasks.OrderBy(x => x.CreatedAt).Select(x => x.ToContract()).ToListAsync(ct);
    }

    private async Task UpdateOwnedAsync(string id, string workerId, Action<DurableOrchestrationTask> update, CancellationToken ct)
    {
        await using var db = new BrainDbContext(options);
        // Executors historically persisted results with the machine name while
        // the concurrent worker leases use MACHINE:slot. Accept the scoped slot
        // owner here, but never accept an unrelated worker.
        var task = await db.OrchestrationTasks.SingleOrDefaultAsync(x => x.Id == id &&
            (x.WorkerId == workerId ||
             (x.WorkerId != null && x.WorkerId.StartsWith(workerId + ":")) ||
             (x.WorkerId != null && workerId.StartsWith(x.WorkerId + ":"))), ct);
        if (task is null) return;
        update(task);
        await db.SaveChangesAsync(ct);
    }
}
