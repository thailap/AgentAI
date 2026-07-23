using Brain.Application.Traceability;
using Npgsql;

namespace Brain.Infrastructure.Traceability;

public sealed class PostgresTraceStore(string connectionString) : ITraceStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS trace_events (
              id text PRIMARY KEY, workspace_id uuid NOT NULL, project_id uuid NOT NULL,
              trace_id text NOT NULL, sequence bigint NOT NULL, kind text NOT NULL,
              actor text NOT NULL, entity_id text NOT NULL, entity_type text NOT NULL,
              idempotency_key text NOT NULL, from_event_id text NULL, relation text NULL,
              data text NULL, occurred_at timestamp with time zone NOT NULL,
              UNIQUE(workspace_id, project_id, idempotency_key),
              UNIQUE(workspace_id, project_id, trace_id, sequence));
            CREATE INDEX IF NOT EXISTS ix_trace_events_scope_trace
              ON trace_events(workspace_id, project_id, trace_id, sequence);
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<TraceEvent> AppendAsync(TraceEventDraft draft, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var lockKey = $"{draft.WorkspaceId:N}:{draft.ProjectId:N}:{draft.TraceId}";
        await using (var traceLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtext(@key))", connection, transaction))
        { traceLock.Parameters.AddWithValue("key", lockKey); await traceLock.ExecuteNonQueryAsync(ct); }

        var existing = await FindByIdempotencyAsync(connection, transaction, draft.WorkspaceId, draft.ProjectId, draft.IdempotencyKey, ct);
        if (existing is not null) { await transaction.CommitAsync(ct); return existing; }

        long sequence;
        await using (var next = new NpgsqlCommand("SELECT COALESCE(MAX(sequence),0)+1 FROM trace_events WHERE workspace_id=@workspace AND project_id=@project AND trace_id=@trace", connection, transaction))
        {
            next.Parameters.AddWithValue("workspace", draft.WorkspaceId); next.Parameters.AddWithValue("project", draft.ProjectId); next.Parameters.AddWithValue("trace", draft.TraceId.Trim());
            sequence = (long)(await next.ExecuteScalarAsync(ct) ?? 1L);
        }
        var created = TraceEvent.Create(draft, sequence);
        await using (var insert = new NpgsqlCommand("INSERT INTO trace_events(id,workspace_id,project_id,trace_id,sequence,kind,actor,entity_id,entity_type,idempotency_key,from_event_id,relation,data,occurred_at) VALUES(@id,@workspace,@project,@trace,@sequence,@kind,@actor,@entityId,@entityType,@key,@from,@relation,@data,@occurred)", connection, transaction))
        {
            AddParameters(insert, created); await insert.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return created;
    }

    public async Task<IReadOnlyList<TraceEvent>> ListAsync(Guid workspaceId, Guid projectId, string traceId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT id,workspace_id,project_id,trace_id,sequence,kind,actor,entity_id,entity_type,idempotency_key,from_event_id,relation,data,occurred_at FROM trace_events WHERE workspace_id=@workspace AND project_id=@project AND trace_id=@trace ORDER BY sequence", connection);
        command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("trace", traceId);
        var result = new List<TraceEvent>(); await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(Read(reader)); return result;
    }

    private static async Task<TraceEvent?> FindByIdempotencyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workspaceId, Guid projectId, string key, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT id,workspace_id,project_id,trace_id,sequence,kind,actor,entity_id,entity_type,idempotency_key,from_event_id,relation,data,occurred_at FROM trace_events WHERE workspace_id=@workspace AND project_id=@project AND idempotency_key=@key", connection, transaction);
        command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("key", key.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    private static TraceEvent Read(NpgsqlDataReader r) => new(r.GetString(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetInt64(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8), r.GetString(9), r.IsDBNull(10) ? null : r.GetString(10), r.IsDBNull(11) ? null : r.GetString(11), r.IsDBNull(12) ? null : r.GetString(12), r.GetFieldValue<DateTimeOffset>(13));
    private static void AddParameters(NpgsqlCommand c, TraceEvent e)
    {
        c.Parameters.AddWithValue("id", e.Id); c.Parameters.AddWithValue("workspace", e.WorkspaceId); c.Parameters.AddWithValue("project", e.ProjectId); c.Parameters.AddWithValue("trace", e.TraceId); c.Parameters.AddWithValue("sequence", e.Sequence); c.Parameters.AddWithValue("kind", e.Kind); c.Parameters.AddWithValue("actor", e.Actor); c.Parameters.AddWithValue("entityId", e.EntityId); c.Parameters.AddWithValue("entityType", e.EntityType); c.Parameters.AddWithValue("key", e.IdempotencyKey); c.Parameters.AddWithValue("from", (object?)e.FromEventId ?? DBNull.Value); c.Parameters.AddWithValue("relation", (object?)e.Relation ?? DBNull.Value); c.Parameters.AddWithValue("data", (object?)e.Data ?? DBNull.Value); c.Parameters.AddWithValue("occurred", e.OccurredAt);
    }
}
