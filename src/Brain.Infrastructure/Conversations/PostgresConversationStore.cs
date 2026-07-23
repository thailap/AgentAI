using Brain.Application.Conversations;
using Npgsql;

namespace Brain.Infrastructure.Conversations;

public sealed class PostgresConversationStore(string connectionString) : IConversationStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS conversation_topics (
              id text PRIMARY KEY, workspace_id uuid NOT NULL, project_id text NOT NULL,
              title text NOT NULL, archived boolean NOT NULL DEFAULT false,
              created_at timestamptz NOT NULL, updated_at timestamptz NOT NULL);
            CREATE INDEX IF NOT EXISTS ix_conversation_topics_scope ON conversation_topics(workspace_id,project_id,updated_at DESC);
            CREATE TABLE IF NOT EXISTS conversation_messages (
              id text PRIMARY KEY, conversation_id text NOT NULL REFERENCES conversation_topics(id),
              role text NOT NULL, content text NOT NULL, task_id text NULL,
              sequence bigint GENERATED ALWAYS AS IDENTITY, created_at timestamptz NOT NULL,
              UNIQUE(conversation_id,task_id,role));
            CREATE INDEX IF NOT EXISTS ix_conversation_messages_order ON conversation_messages(conversation_id,sequence);
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<ConversationTopic> EnsureTopicAsync(string id, Guid workspaceId, string projectId, string firstMessage, CancellationToken ct = default)
    {
        await InitializeAsync(ct); var now = DateTimeOffset.UtcNow; var title = ConversationService.AutoTitle(firstMessage);
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO conversation_topics(id,workspace_id,project_id,title,created_at,updated_at)
            VALUES(@id,@workspace,@project,@title,@now,@now)
            ON CONFLICT(id) DO UPDATE SET updated_at=conversation_topics.updated_at
            WHERE conversation_topics.workspace_id=@workspace AND conversation_topics.project_id=@project
            RETURNING id,workspace_id,project_id,title,archived,created_at,updated_at;
            """, connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("title", title); command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("conversation_scope_mismatch");
        return ReadTopic(reader);
    }

    public async Task<IReadOnlyList<ConversationTopic>> ListTopicsAsync(Guid workspaceId, string projectId, bool includeArchived, string? query, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT id,workspace_id,project_id,title,archived,created_at,updated_at FROM conversation_topics WHERE workspace_id=@workspace AND project_id=@project AND (@archived OR archived=false) AND (@query='' OR title ILIKE '%' || @query || '%') ORDER BY updated_at DESC", connection);
        command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("archived", includeArchived); command.Parameters.AddWithValue("query", query?.Trim() ?? "");
        var result = new List<ConversationTopic>(); await using var reader = await command.ExecuteReaderAsync(ct); while (await reader.ReadAsync(ct)) result.Add(ReadTopic(reader)); return result;
    }

    public async Task<ConversationTopic?> UpdateTopicAsync(string id, Guid workspaceId, string projectId, string? title, bool? archived, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("UPDATE conversation_topics SET title=COALESCE(NULLIF(@title,''),title), archived=COALESCE(@archived,archived), updated_at=@now WHERE id=@id AND workspace_id=@workspace AND project_id=@project RETURNING id,workspace_id,project_id,title,archived,created_at,updated_at", connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("title", (object?)title ?? DBNull.Value); command.Parameters.AddWithValue("archived", (object?)archived ?? DBNull.Value); command.Parameters.AddWithValue("now", DateTimeOffset.UtcNow);
        await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? ReadTopic(reader) : null;
    }

    public async Task<ConversationMessage> AppendMessageAsync(string conversationId, Guid workspaceId, string projectId, string role, string content, string? taskId, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct); var id = Guid.NewGuid().ToString("n"); var now = DateTimeOffset.UtcNow;
        await using var command = new NpgsqlCommand("""
            INSERT INTO conversation_messages(id,conversation_id,role,content,task_id,created_at)
            SELECT @id,t.id,@role,@content,@task,@now FROM conversation_topics t WHERE t.id=@conversation AND t.workspace_id=@workspace AND t.project_id=@project
            ON CONFLICT(conversation_id,task_id,role) DO UPDATE SET content=EXCLUDED.content
            RETURNING id,conversation_id,role,content,task_id,sequence,created_at;
            """, connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("conversation", conversationId); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId); command.Parameters.AddWithValue("role", role); command.Parameters.AddWithValue("content", content); command.Parameters.AddWithValue("task", (object?)taskId ?? DBNull.Value); command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(ct); if (!await reader.ReadAsync(ct)) throw new InvalidOperationException("conversation_not_found"); return ReadMessage(reader);
    }

    public async Task<IReadOnlyList<ConversationMessage>> ListMessagesAsync(string conversationId, Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT m.id,m.conversation_id,m.role,m.content,m.task_id,m.sequence,m.created_at FROM conversation_messages m JOIN conversation_topics t ON t.id=m.conversation_id WHERE t.id=@id AND t.workspace_id=@workspace AND t.project_id=@project ORDER BY m.sequence", connection);
        command.Parameters.AddWithValue("id", conversationId); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId);
        var result = new List<ConversationMessage>(); await using var reader = await command.ExecuteReaderAsync(ct); while (await reader.ReadAsync(ct)) result.Add(ReadMessage(reader)); return result;
    }

    private static ConversationTopic ReadTopic(NpgsqlDataReader r) => new(r.GetString(0),r.GetGuid(1),r.GetString(2),r.GetString(3),r.GetBoolean(4),r.GetFieldValue<DateTimeOffset>(5),r.GetFieldValue<DateTimeOffset>(6));
    private static ConversationMessage ReadMessage(NpgsqlDataReader r) => new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.IsDBNull(4)?null:r.GetString(4),r.GetInt64(5),r.GetFieldValue<DateTimeOffset>(6));
}
