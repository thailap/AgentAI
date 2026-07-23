using System.Text.Json;
using Brain.Application.Interviews;
using Npgsql;

namespace Brain.Infrastructure.Interviews;

public sealed class PostgresAstraInterviewStore(string connectionString) : IAstraInterviewStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS astra_interview_sessions (
                id uuid PRIMARY KEY,
                workspace_id uuid NOT NULL,
                project_id text NOT NULL,
                topic text NOT NULL,
                state text NOT NULL,
                question_json jsonb NOT NULL,
                answer text NULL,
                created_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_astra_interview_active
                ON astra_interview_sessions(workspace_id, project_id, topic, state);
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<AstraInterviewSession> EnsureNanobotAsync(Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId)) throw new ArgumentException("Workspace and project scope are required.");
        var existing = await GetActiveAsync(workspaceId, projectId, ct);
        if (existing is not null) return existing;
        var session = AstraInterviewPolicy.StartNanobotInterview(workspaceId, projectId, DateTimeOffset.UtcNow);
        const string sql = """
            INSERT INTO astra_interview_sessions(id,workspace_id,project_id,topic,state,question_json,answer,created_at,updated_at)
            VALUES(@id,@workspace,@project,@topic,@state,@question::jsonb,@answer,@created,@updated)
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        Bind(command, session);
        await command.ExecuteNonQueryAsync(ct);
        return session;
    }

    public async Task<AstraInterviewSession?> GetActiveAsync(Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT id,workspace_id,project_id,topic,state,question_json::text,answer,created_at,updated_at
            FROM astra_interview_sessions
            WHERE workspace_id=@workspace AND project_id=@project AND state='waiting_user'
            ORDER BY created_at DESC LIMIT 1
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    public async Task<AstraInterviewSession?> AnswerAsync(Guid id, Guid workspaceId, string projectId, string answer, CancellationToken ct = default)
    {
        var current = await GetByIdAsync(id, workspaceId, projectId, ct);
        if (current is null) return null;
        if (current.State == "completed" && string.Equals(current.Answer, answer.Trim(), StringComparison.OrdinalIgnoreCase)) return current;
        if (current.State != "waiting_user") return null;
        var answered = AstraInterviewPolicy.Answer(current, answer, DateTimeOffset.UtcNow);
        const string sql = """
            UPDATE astra_interview_sessions SET state=@state,answer=@answer,updated_at=@updated
            WHERE id=@id AND workspace_id=@workspace AND project_id=@project AND state='waiting_user'
            """;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("state", answered.State);
        command.Parameters.AddWithValue("answer", answered.Answer!);
        command.Parameters.AddWithValue("updated", answered.UpdatedAt);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("project", projectId.Trim());
        return await command.ExecuteNonQueryAsync(ct) == 1 ? answered : null;
    }

    private async Task<AstraInterviewSession?> GetByIdAsync(Guid id, Guid workspaceId, string projectId, CancellationToken ct)
    {
        const string sql = "SELECT id,workspace_id,project_id,topic,state,question_json::text,answer,created_at,updated_at FROM astra_interview_sessions WHERE id=@id AND workspace_id=@workspace AND project_id=@project";
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Read(reader) : null;
    }

    private static void Bind(NpgsqlCommand command, AstraInterviewSession session)
    {
        command.Parameters.AddWithValue("id", session.Id); command.Parameters.AddWithValue("workspace", session.WorkspaceId);
        command.Parameters.AddWithValue("project", session.ProjectId); command.Parameters.AddWithValue("topic", session.Topic);
        command.Parameters.AddWithValue("state", session.State); command.Parameters.AddWithValue("question", JsonSerializer.Serialize(session.Question));
        command.Parameters.AddWithValue("answer", (object?)session.Answer ?? DBNull.Value); command.Parameters.AddWithValue("created", session.CreatedAt);
        command.Parameters.AddWithValue("updated", session.UpdatedAt);
    }

    private static AstraInterviewSession Read(NpgsqlDataReader reader) => new(
        reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
        JsonSerializer.Deserialize<AstraInterviewQuestion>(reader.GetString(5)) ?? throw new InvalidDataException("Interview question is invalid."),
        reader.IsDBNull(6) ? null : reader.GetString(6), reader.GetFieldValue<DateTimeOffset>(7), reader.GetFieldValue<DateTimeOffset>(8));
}
