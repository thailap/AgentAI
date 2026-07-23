using Brain.Application.Governance;
using Npgsql;

namespace Brain.Infrastructure.Governance;

public sealed class PostgresApprovalStore(string connectionString) : IApprovalStore
{
    private const string RequestColumns = "id,workspace_id,project_id,trace_id,correlation_id,action_type,action_hash,target,status,actor,reason,rollback_reference,idempotency_key,created_at,updated_at";
    private const string DecisionColumns = "id,approval_request_id,workspace_id,project_id,status,action_hash,actor,reason,rollback_reference,idempotency_key,decided_at";

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS approval_requests (
              id text PRIMARY KEY,
              workspace_id uuid NOT NULL,
              project_id text NOT NULL,
              trace_id text NULL,
              correlation_id text NULL,
              action_type text NOT NULL,
              action_hash char(64) NOT NULL,
              target text NOT NULL,
              status text NOT NULL,
              actor text NOT NULL,
              reason text NULL,
              rollback_reference text NULL,
              idempotency_key text NOT NULL,
              created_at timestamp with time zone NOT NULL,
              updated_at timestamp with time zone NOT NULL,
              UNIQUE(workspace_id, project_id, idempotency_key));
            CREATE INDEX IF NOT EXISTS ix_approval_requests_scope_status
              ON approval_requests(workspace_id, project_id, status, updated_at DESC);
            CREATE INDEX IF NOT EXISTS ix_approval_requests_scope_action
              ON approval_requests(workspace_id, project_id, action_type, action_hash);
            CREATE TABLE IF NOT EXISTS approval_decisions (
              id text PRIMARY KEY,
              approval_request_id text NOT NULL REFERENCES approval_requests(id) ON DELETE RESTRICT,
              workspace_id uuid NOT NULL,
              project_id text NOT NULL,
              status text NOT NULL,
              action_hash char(64) NOT NULL,
              actor text NOT NULL,
              reason text NOT NULL,
              rollback_reference text NULL,
              idempotency_key text NOT NULL,
              decided_at timestamp with time zone NOT NULL,
              UNIQUE(approval_request_id, idempotency_key));
            CREATE INDEX IF NOT EXISTS ix_approval_decisions_scope_request
              ON approval_decisions(workspace_id, project_id, approval_request_id, decided_at);
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<ApprovalRequest> CreateAsync(ApprovalRequestDraft draft, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var candidate = ApprovalRequest.Create(draft);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO approval_requests(id,workspace_id,project_id,trace_id,correlation_id,action_type,action_hash,target,status,actor,reason,rollback_reference,idempotency_key,created_at,updated_at)
            VALUES(@id,@workspace,@project,@trace,@correlation,@actionType,@actionHash,@target,@status,@actor,@reason,@rollback,@key,@created,@updated)
            ON CONFLICT(workspace_id,project_id,idempotency_key) DO NOTHING
            """, connection, transaction))
        {
            AddRequestParameters(insert, candidate);
            await insert.ExecuteNonQueryAsync(ct);
        }
        var result = await GetByIdempotencyAsync(connection, transaction, draft.WorkspaceId, draft.ProjectId.Trim(), draft.IdempotencyKey.Trim(), ct)
            ?? throw new InvalidOperationException("Approval idempotency record was not persisted.");
        await transaction.CommitAsync(ct);
        return result;
    }

    public async Task<ApprovalRequest?> GetAsync(Guid workspaceId, string projectId, string id, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand($"SELECT {RequestColumns} FROM approval_requests WHERE workspace_id=@workspace AND project_id=@project AND id=@id", connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadRequest(reader) : null;
    }

    public async Task<IReadOnlyList<ApprovalRequest>> ListAsync(Guid workspaceId, string projectId, ApprovalStatus? status = null, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        var sql = $"SELECT {RequestColumns} FROM approval_requests WHERE workspace_id=@workspace AND project_id=@project"
            + (status.HasValue ? " AND status=@status" : string.Empty)
            + " ORDER BY updated_at DESC, id";
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId);
        if (status.HasValue) command.Parameters.AddWithValue("status", ToDb(status.Value));
        var result = new List<ApprovalRequest>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(ReadRequest(reader));
        return result;
    }

    public async Task<ApprovalDecisionResult> DecideAsync(ApprovalDecisionDraft draft, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        ApprovalRequest request;
        await using (var select = new NpgsqlCommand($"SELECT {RequestColumns} FROM approval_requests WHERE id=@id AND workspace_id=@workspace AND project_id=@project FOR UPDATE", connection, transaction))
        {
            select.Parameters.AddWithValue("id", draft.ApprovalRequestId);
            select.Parameters.AddWithValue("workspace", draft.WorkspaceId);
            select.Parameters.AddWithValue("project", draft.ProjectId);
            await using var reader = await select.ExecuteReaderAsync(ct);
            request = await reader.ReadAsync(ct) ? ReadRequest(reader) : throw new KeyNotFoundException("Approval request was not found in the selected scope.");
        }
        if (!string.Equals(request.ActionHash, ApprovalActionHash.Normalize(draft.ActionHash), StringComparison.Ordinal))
            throw new InvalidOperationException("Approval action hash mismatch.");

        var duplicate = await FindDecisionByIdempotencyAsync(connection, transaction, request.Id, draft.IdempotencyKey, ct);
        if (duplicate is not null)
        {
            await transaction.CommitAsync(ct);
            return new ApprovalDecisionResult(request, duplicate);
        }
        if (!ApprovalService.CanTransition(request.Status, draft.Status))
            throw new InvalidOperationException($"Cannot transition approval from {request.Status} to {draft.Status}.");

        var decision = ApprovalDecision.Create(draft);
        await using (var insert = new NpgsqlCommand("""
            INSERT INTO approval_decisions(id,approval_request_id,workspace_id,project_id,status,action_hash,actor,reason,rollback_reference,idempotency_key,decided_at)
            VALUES(@id,@request,@workspace,@project,@status,@actionHash,@actor,@reason,@rollback,@key,@decided)
            """, connection, transaction))
        {
            AddDecisionParameters(insert, decision);
            await insert.ExecuteNonQueryAsync(ct);
        }
        await using (var update = new NpgsqlCommand("UPDATE approval_requests SET status=@status,updated_at=@updated WHERE id=@id", connection, transaction))
        {
            update.Parameters.AddWithValue("status", ToDb(draft.Status));
            update.Parameters.AddWithValue("updated", draft.DecidedAt);
            update.Parameters.AddWithValue("id", request.Id);
            await update.ExecuteNonQueryAsync(ct);
        }
        var updated = request with
        {
            Status = draft.Status,
            UpdatedAt = draft.DecidedAt,
        };
        await transaction.CommitAsync(ct);
        return new ApprovalDecisionResult(updated, decision);
    }

    public async Task<IReadOnlyList<ApprovalDecision>> ListDecisionsAsync(Guid workspaceId, string projectId, string approvalRequestId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand($"SELECT {DecisionColumns} FROM approval_decisions WHERE workspace_id=@workspace AND project_id=@project AND approval_request_id=@request ORDER BY decided_at,id", connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("request", approvalRequestId);
        var result = new List<ApprovalDecision>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) result.Add(ReadDecision(reader));
        return result;
    }

    private static async Task<ApprovalRequest?> GetByIdempotencyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workspaceId, string projectId, string key, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT {RequestColumns} FROM approval_requests WHERE workspace_id=@workspace AND project_id=@project AND idempotency_key=@key", connection, transaction);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("key", key);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadRequest(reader) : null;
    }

    private static async Task<ApprovalDecision?> FindDecisionByIdempotencyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string requestId, string key, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand($"SELECT {DecisionColumns} FROM approval_decisions WHERE approval_request_id=@request AND idempotency_key=@key", connection, transaction);
        command.Parameters.AddWithValue("request", requestId);
        command.Parameters.AddWithValue("key", key.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? ReadDecision(reader) : null;
    }

    private static ApprovalRequest ReadRequest(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.GetGuid(1), reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
        ParseActionType(reader.GetString(5)), reader.GetString(6).Trim(), reader.GetString(7),
        ParseStatus(reader.GetString(8)), reader.GetString(9), reader.IsDBNull(10) ? null : reader.GetString(10),
        reader.IsDBNull(11) ? null : reader.GetString(11), reader.GetString(12),
        reader.GetFieldValue<DateTimeOffset>(13), reader.GetFieldValue<DateTimeOffset>(14), []);

    private static ApprovalDecision ReadDecision(NpgsqlDataReader reader) => new(
        reader.GetString(0), reader.GetString(1), reader.GetGuid(2), reader.GetString(3),
        ParseStatus(reader.GetString(4)), reader.GetString(5).Trim(), reader.GetString(6), reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetString(9), reader.GetFieldValue<DateTimeOffset>(10));

    private static void AddRequestParameters(NpgsqlCommand command, ApprovalRequest request)
    {
        command.Parameters.AddWithValue("id", request.Id);
        command.Parameters.AddWithValue("workspace", request.WorkspaceId);
        command.Parameters.AddWithValue("project", request.ProjectId);
        command.Parameters.AddWithValue("trace", (object?)request.TraceId ?? DBNull.Value);
        command.Parameters.AddWithValue("correlation", (object?)request.CorrelationId ?? DBNull.Value);
        command.Parameters.AddWithValue("actionType", ToDb(request.ActionType));
        command.Parameters.AddWithValue("actionHash", request.ActionHash);
        command.Parameters.AddWithValue("target", request.Target);
        command.Parameters.AddWithValue("status", ToDb(request.Status));
        command.Parameters.AddWithValue("actor", request.Actor);
        command.Parameters.AddWithValue("reason", (object?)request.Reason ?? DBNull.Value);
        command.Parameters.AddWithValue("rollback", (object?)request.RollbackReference ?? DBNull.Value);
        command.Parameters.AddWithValue("key", request.IdempotencyKey);
        command.Parameters.AddWithValue("created", request.CreatedAt);
        command.Parameters.AddWithValue("updated", request.UpdatedAt);
    }

    private static void AddDecisionParameters(NpgsqlCommand command, ApprovalDecision decision)
    {
        command.Parameters.AddWithValue("id", decision.Id);
        command.Parameters.AddWithValue("request", decision.ApprovalRequestId);
        command.Parameters.AddWithValue("workspace", decision.WorkspaceId);
        command.Parameters.AddWithValue("project", decision.ProjectId);
        command.Parameters.AddWithValue("status", ToDb(decision.Status));
        command.Parameters.AddWithValue("actionHash", decision.ActionHash);
        command.Parameters.AddWithValue("actor", decision.Actor);
        command.Parameters.AddWithValue("reason", decision.Reason);
        command.Parameters.AddWithValue("rollback", (object?)decision.RollbackReference ?? DBNull.Value);
        command.Parameters.AddWithValue("key", decision.IdempotencyKey);
        command.Parameters.AddWithValue("decided", decision.DecidedAt);
    }

    private static string ToDb<T>(T value) where T : struct, Enum => value.ToString().ToLowerInvariant();
    private static ApprovalStatus ParseStatus(string value) => Enum.Parse<ApprovalStatus>(value, true);
    private static ApprovalActionType ParseActionType(string value) => Enum.Parse<ApprovalActionType>(value, true);
}
