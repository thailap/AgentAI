using Brain.Application.Knowledge;
using Brain.Domain.Knowledge;
using Brain.SharedKernel.Ids;
using Npgsql;

namespace Brain.Infrastructure.Knowledge;

public sealed class PostgresDocumentStore(string connectionString) : IDocumentImportStore, IKnowledgeSearchStore, IKnowledgeDocumentReader
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS knowledge_documents (
              id uuid PRIMARY KEY, workspace_id uuid NOT NULL, project_id uuid NOT NULL,
              title text NOT NULL DEFAULT '', source_owner text NOT NULL, version text NOT NULL, classification text NOT NULL,
              content_type text NOT NULL, checksum text NOT NULL, content text NOT NULL,
              is_untrusted boolean NOT NULL, provenance text NOT NULL, state text NOT NULL,
              search_vector tsvector NOT NULL DEFAULT ''::tsvector,
              UNIQUE(workspace_id, project_id, checksum, version));
            CREATE INDEX IF NOT EXISTS ix_knowledge_documents_scope ON knowledge_documents(workspace_id, project_id, state);
            ALTER TABLE knowledge_documents ADD COLUMN IF NOT EXISTS search_vector tsvector NOT NULL DEFAULT ''::tsvector;
            ALTER TABLE knowledge_documents ADD COLUMN IF NOT EXISTS title text NOT NULL DEFAULT '';
            CREATE OR REPLACE FUNCTION knowledge_documents_update_search_vector()
            RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              NEW.search_vector := to_tsvector('simple', COALESCE(NEW.content, ''));
              RETURN NEW;
            END;
            $$;
            DROP TRIGGER IF EXISTS trg_knowledge_documents_search_vector ON knowledge_documents;
            CREATE TRIGGER trg_knowledge_documents_search_vector
              BEFORE INSERT OR UPDATE OF content ON knowledge_documents
              FOR EACH ROW EXECUTE FUNCTION knowledge_documents_update_search_vector();
            UPDATE knowledge_documents SET search_vector = to_tsvector('simple', COALESCE(content, ''))
              WHERE search_vector IS NULL OR search_vector <> to_tsvector('simple', COALESCE(content, ''));
            CREATE INDEX IF NOT EXISTS ix_knowledge_documents_scope_search ON knowledge_documents USING GIN(search_vector);
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<KnowledgeDocument?> FindAsync(WorkspaceId workspaceId, ProjectId projectId, string checksum, string version, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT id, title, source_owner, version, classification, content_type, checksum, content, is_untrusted, provenance, state FROM knowledge_documents WHERE workspace_id=@workspace AND project_id=@project AND checksum=@checksum AND version=@version", connection);
        command.Parameters.AddWithValue("workspace", workspaceId.Value); command.Parameters.AddWithValue("project", projectId.Value); command.Parameters.AddWithValue("checksum", checksum); command.Parameters.AddWithValue("version", version);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new KnowledgeDocument(projectId, workspaceId, reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7), reader.GetBoolean(8), reader.GetString(9), Enum.Parse<ImportJobState>(reader.GetString(10)), reader.GetGuid(0), reader.GetString(1));
    }

    public async Task SaveAsync(KnowledgeDocument document, CancellationToken ct = default)
    {
        if (document.WorkspaceId.Value == Guid.Empty || document.ProjectId.Value == Guid.Empty) throw new ArgumentException("Knowledge document scope is required.", nameof(document));
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("INSERT INTO knowledge_documents (id,workspace_id,project_id,title,source_owner,version,classification,content_type,checksum,content,is_untrusted,provenance,state) VALUES (@id,@workspace,@project,@title,@owner,@version,@classification,@contentType,@checksum,@content,@untrusted,@provenance,@state) ON CONFLICT (workspace_id,project_id,checksum,version) DO NOTHING", connection);
        command.Parameters.AddWithValue("id", document.Id); command.Parameters.AddWithValue("workspace", document.WorkspaceId.Value); command.Parameters.AddWithValue("project", document.ProjectId.Value); command.Parameters.AddWithValue("title", document.Title ?? string.Empty); command.Parameters.AddWithValue("owner", document.SourceOwner); command.Parameters.AddWithValue("version", document.Version); command.Parameters.AddWithValue("classification", document.Classification); command.Parameters.AddWithValue("contentType", document.ContentType); command.Parameters.AddWithValue("checksum", document.Checksum); command.Parameters.AddWithValue("content", document.Content); command.Parameters.AddWithValue("untrusted", document.IsUntrusted); command.Parameters.AddWithValue("provenance", document.Provenance); command.Parameters.AddWithValue("state", document.State.ToString());
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<KnowledgeSearchHit>> SearchAsync(SearchKnowledgeRequest request, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT id, content, source_owner, version, provenance, checksum, ts_rank(search_vector, plainto_tsquery('simple', @query)) FROM knowledge_documents WHERE workspace_id=@workspace AND project_id=@project AND state='Ready' AND search_vector @@ plainto_tsquery('simple', @query) ORDER BY 7 DESC LIMIT @limit", connection);
        command.Parameters.AddWithValue("workspace", request.WorkspaceId.Value); command.Parameters.AddWithValue("project", request.ProjectId.Value); command.Parameters.AddWithValue("query", request.Query); command.Parameters.AddWithValue("limit", Math.Clamp(request.Limit, 1, 100));
        var result = new List<KnowledgeSearchHit>(); await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) { var content=reader.GetString(1); var checksum=reader.GetString(5); result.Add(new(reader.GetGuid(0), content[..Math.Min(240,content.Length)], $"{reader.GetString(2)} · {reader.GetString(3)} · {checksum[..Math.Min(12,checksum.Length)]}", reader.GetString(3), reader.GetString(2), reader.GetString(4), reader.GetDouble(6))); }
        return result;
    }

    public Task<IReadOnlyList<KnowledgeDocumentSummary>> ListAsync(WorkspaceId workspaceId, ProjectId projectId, int limit, CancellationToken ct = default) =>
        ListAsync(workspaceId, projectId, null, limit, ct);

    public async Task<IReadOnlyList<KnowledgeDocumentSummary>> ListAsync(WorkspaceId workspaceId, ProjectId projectId, string? query, int limit, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        const string sql = """
            SELECT id, title, content, source_owner, version, classification, content_type, is_untrusted, provenance
            FROM knowledge_documents
            WHERE workspace_id = @workspace
              AND project_id = @project
              AND state = 'Ready'
              AND (@query IS NULL OR search_vector @@ plainto_tsquery('simple', @query))
            ORDER BY id
            LIMIT @limit
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("workspace", workspaceId.Value);
        command.Parameters.AddWithValue("project", projectId.Value);
        command.Parameters.Add("query", NpgsqlTypes.NpgsqlDbType.Text).Value = (object?)query ?? DBNull.Value;
        command.Parameters.AddWithValue("limit", Math.Clamp(limit, 1, 100));
        var result = new List<KnowledgeDocumentSummary>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var title = reader.GetString(1);
            var content = reader.GetString(2);
            result.Add(new KnowledgeDocumentSummary(
                reader.GetGuid(0),
                string.IsNullOrWhiteSpace(title) ? ExtractTitle(content, reader.GetString(3)) : title,
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetBoolean(7),
                reader.GetString(8)));
        }

        return result;
    }

    public async Task<KnowledgeDocumentDetail?> GetAsync(WorkspaceId workspaceId, ProjectId projectId, Guid documentId, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        const string sql = """
            SELECT title, content, source_owner, version, classification, content_type, is_untrusted, provenance
            FROM knowledge_documents
            WHERE id = @id AND workspace_id = @workspace AND project_id = @project AND state = 'Ready'
            """;
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", documentId);
        command.Parameters.AddWithValue("workspace", workspaceId.Value);
        command.Parameters.AddWithValue("project", projectId.Value);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;

        var title = reader.GetString(0);
        var content = reader.GetString(1);
        var sourceOwner = reader.GetString(2);
        return new KnowledgeDocumentDetail(documentId, string.IsNullOrWhiteSpace(title) ? ExtractTitle(content, sourceOwner) : title, sourceOwner, reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetBoolean(6), reader.GetString(7), content);
    }

    private static string ExtractTitle(string content, string fallback)
    {
        var firstLine = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line));
        if (string.IsNullOrWhiteSpace(firstLine)) return fallback;
        return firstLine.TrimStart('#', ' ').Trim();
    }
}
