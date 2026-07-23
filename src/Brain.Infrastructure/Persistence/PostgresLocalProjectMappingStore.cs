using Brain.Application.Projects;
using Npgsql;

namespace Brain.Infrastructure.Persistence;

public sealed class PostgresLocalProjectMappingStore(string connectionString) : ILocalProjectMappingStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS local_project_mappings (
              project_id uuid PRIMARY KEY, workspace_id uuid NOT NULL,
              normalized_path text NOT NULL, name text NOT NULL, slug text NOT NULL,
              mapped_at timestamp with time zone NOT NULL,
              UNIQUE(workspace_id, normalized_path));
            CREATE INDEX IF NOT EXISTS ix_local_project_mappings_scope
              ON local_project_mappings(workspace_id, project_id);
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using (var projectLock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtext(@key))", connection, transaction))
        { projectLock.Parameters.AddWithValue("key", $"{workspaceId:N}:{normalizedPath}"); await projectLock.ExecuteNonQueryAsync(ct); }

        var existing = await FindAsync(connection, transaction, workspaceId, normalizedPath, ct);
        if (existing is not null) { await transaction.CommitAsync(ct); return existing; }

        await using (var workspace = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM workspaces WHERE \"Id\"=@workspace)", connection, transaction))
        {
            workspace.Parameters.AddWithValue("workspace", workspaceId);
            if ((bool)(await workspace.ExecuteScalarAsync(ct) ?? false) is false) throw new InvalidOperationException("workspace_not_found");
        }

        var projectId = Guid.NewGuid();
        var effectiveSlug = slug;
        await using (var collision = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM projects WHERE \"WorkspaceId\"=@workspace AND \"Slug\"=@slug)", connection, transaction))
        {
            collision.Parameters.AddWithValue("workspace", workspaceId); collision.Parameters.AddWithValue("slug", slug);
            if ((bool)(await collision.ExecuteScalarAsync(ct) ?? false))
                effectiveSlug = $"{slug}-{projectId:N}"[..(slug.Length + 9)];
        }
        var mappedAt = DateTimeOffset.UtcNow;
        await using (var project = new NpgsqlCommand("INSERT INTO projects(\"Id\",\"WorkspaceId\",\"Name\",\"Slug\") VALUES(@id,@workspace,@name,@slug)", connection, transaction))
        {
            project.Parameters.AddWithValue("id", projectId); project.Parameters.AddWithValue("workspace", workspaceId); project.Parameters.AddWithValue("name", name); project.Parameters.AddWithValue("slug", effectiveSlug); await project.ExecuteNonQueryAsync(ct);
        }
        await using (var mapping = new NpgsqlCommand("INSERT INTO local_project_mappings(project_id,workspace_id,normalized_path,name,slug,mapped_at) VALUES(@id,@workspace,@path,@name,@slug,@mapped)", connection, transaction))
        {
            mapping.Parameters.AddWithValue("id", projectId); mapping.Parameters.AddWithValue("workspace", workspaceId); mapping.Parameters.AddWithValue("path", normalizedPath); mapping.Parameters.AddWithValue("name", name); mapping.Parameters.AddWithValue("slug", effectiveSlug); mapping.Parameters.AddWithValue("mapped", mappedAt); await mapping.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return new(projectId, workspaceId, normalizedPath, name, effectiveSlug, mappedAt);
    }

    public async Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectKey)) return null;
        await InitializeAsync(ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT project_id,workspace_id,normalized_path,name,slug,mapped_at
            FROM local_project_mappings
            WHERE workspace_id=@workspace AND (slug=@projectKey OR project_id::text=@projectKey)
            LIMIT 1;
            """, connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        command.Parameters.AddWithValue("projectKey", projectKey.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetFieldValue<DateTimeOffset>(5))
            : null;
    }

    private static async Task<LocalProjectMapping?> FindAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid workspaceId, string path, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand("SELECT project_id,workspace_id,normalized_path,name,slug,mapped_at FROM local_project_mappings WHERE workspace_id=@workspace AND normalized_path=@path", connection, transaction);
        command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("path", path);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetFieldValue<DateTimeOffset>(5)) : null;
    }
}
