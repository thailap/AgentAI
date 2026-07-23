using Brain.Application.Evolution;
using Npgsql;

namespace Brain.Infrastructure.Evolution;

public sealed class PostgresAstraEvolutionStore(string connectionString) : IAstraEvolutionStore
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS astra_evolution_profile (
              id smallint PRIMARY KEY CHECK (id = 1), level integer NOT NULL, xp integer NOT NULL,
              stage text NOT NULL, active_skill text NOT NULL, pet text NOT NULL,
              active_item text NOT NULL, updated_at timestamptz NOT NULL);
            CREATE TABLE IF NOT EXISTS astra_evolution_events (
              idempotency_key text PRIMARY KEY, skill text NOT NULL, xp integer NOT NULL,
              evidence_reference text NOT NULL, workspace_id uuid NOT NULL, project_id text NOT NULL,
              occurred_at timestamptz NOT NULL);
            CREATE TABLE IF NOT EXISTS astra_research_signals (
              id bigserial PRIMARY KEY, source text NOT NULL, url text NOT NULL, title text NOT NULL,
              relevance double precision NOT NULL, confidence double precision NOT NULL,
              growth double precision NOT NULL, official boolean NOT NULL, observed_at timestamptz NOT NULL,
              UNIQUE(source, url, observed_at));
            CREATE TABLE IF NOT EXISTS astra_evolution_items (
              id text PRIMARY KEY, name text NOT NULL, skill text NOT NULL, rarity text NOT NULL,
              market_score double precision NOT NULL, status text NOT NULL, source_url text NOT NULL,
              reason text NOT NULL, created_at timestamptz NOT NULL);
            CREATE TABLE IF NOT EXISTS astra_research_sessions (
              id uuid PRIMARY KEY, workspace_id uuid NOT NULL, project_id text NOT NULL,
              trace_id text NOT NULL, keywords jsonb NOT NULL, state text NOT NULL,
              signal_count integer NOT NULL DEFAULT 0, conclusion text NULL, error text NULL,
              created_at timestamptz NOT NULL, updated_at timestamptz NOT NULL, retry_of uuid NULL);
            CREATE INDEX IF NOT EXISTS ix_astra_research_sessions_scope ON astra_research_sessions(workspace_id, project_id, created_at DESC);
            INSERT INTO astra_evolution_profile(id,level,xp,stage,active_skill,pet,active_item,updated_at)
            VALUES(1,1,0,'Core Chamber','core','Nova','Core Halo',now()) ON CONFLICT(id) DO NOTHING;
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<AstraEvolutionProfile> GetAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return await ReadProfileAsync(connection, null, ct);
    }

    public async Task<AstraEvolutionProfile> ApplyEventAsync(AstraEvolutionEvent evolutionEvent, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(evolutionEvent.EvidenceReference)) throw new ArgumentException("Evidence reference is required.", nameof(evolutionEvent));
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        var current = await ReadProfileAsync(connection, transaction, ct, forUpdate: true);
        await using var insert = new NpgsqlCommand("""
            INSERT INTO astra_evolution_events(idempotency_key,skill,xp,evidence_reference,workspace_id,project_id,occurred_at)
            VALUES(@key,@skill,@xp,@evidence,@workspace,@project,@occurred) ON CONFLICT(idempotency_key) DO NOTHING
            """, connection, transaction);
        insert.Parameters.AddWithValue("key", evolutionEvent.IdempotencyKey);
        insert.Parameters.AddWithValue("skill", evolutionEvent.Skill);
        insert.Parameters.AddWithValue("xp", evolutionEvent.Xp);
        insert.Parameters.AddWithValue("evidence", evolutionEvent.EvidenceReference);
        insert.Parameters.AddWithValue("workspace", evolutionEvent.WorkspaceId);
        insert.Parameters.AddWithValue("project", evolutionEvent.ProjectId);
        insert.Parameters.AddWithValue("occurred", evolutionEvent.OccurredAt);
        if (await insert.ExecuteNonQueryAsync(ct) == 0) { await transaction.CommitAsync(ct); return current; }

        var updated = AstraEvolutionPolicy.Apply(current, evolutionEvent);
        await using var update = new NpgsqlCommand("""
            UPDATE astra_evolution_profile SET level=@level,xp=@xp,stage=@stage,active_skill=@skill,
              pet=@pet,active_item=@item,updated_at=@updated WHERE id=1
            """, connection, transaction);
        update.Parameters.AddWithValue("level", updated.Level); update.Parameters.AddWithValue("xp", updated.Xp);
        update.Parameters.AddWithValue("stage", updated.Stage); update.Parameters.AddWithValue("skill", updated.ActiveSkill);
        update.Parameters.AddWithValue("pet", updated.Pet); update.Parameters.AddWithValue("item", updated.ActiveItem);
        update.Parameters.AddWithValue("updated", updated.UpdatedAt);
        await update.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
        return updated;
    }

    public async Task<EvolutionItem?> SaveResearchAsync(IReadOnlyCollection<ResearchSignal> signals, CancellationToken ct = default)
    {
        var item = AstraMarketItemForge.CreateItem(signals);
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        foreach (var signal in signals)
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO astra_research_signals(source,url,title,relevance,confidence,growth,official,observed_at)
                VALUES(@source,@url,@title,@relevance,@confidence,@growth,@official,@observed)
                ON CONFLICT(source,url,observed_at) DO NOTHING
                """, connection, transaction);
            command.Parameters.AddWithValue("source", signal.Source); command.Parameters.AddWithValue("url", signal.Url);
            command.Parameters.AddWithValue("title", signal.Title); command.Parameters.AddWithValue("relevance", signal.Relevance);
            command.Parameters.AddWithValue("confidence", signal.Confidence); command.Parameters.AddWithValue("growth", signal.Growth);
            command.Parameters.AddWithValue("official", signal.Official); command.Parameters.AddWithValue("observed", signal.ObservedAt);
            await command.ExecuteNonQueryAsync(ct);
        }
        if (item is not null)
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO astra_evolution_items(id,name,skill,rarity,market_score,status,source_url,reason,created_at)
                VALUES(@id,@name,@skill,@rarity,@score,@status,@url,@reason,@created)
                ON CONFLICT(id) DO UPDATE SET market_score=excluded.market_score,status=excluded.status,reason=excluded.reason
                """, connection, transaction);
            command.Parameters.AddWithValue("id", item.Id); command.Parameters.AddWithValue("name", item.Name);
            command.Parameters.AddWithValue("skill", item.Skill); command.Parameters.AddWithValue("rarity", item.Rarity);
            command.Parameters.AddWithValue("score", item.MarketScore); command.Parameters.AddWithValue("status", item.Status);
            command.Parameters.AddWithValue("url", item.SourceUrl); command.Parameters.AddWithValue("reason", item.Reason);
            command.Parameters.AddWithValue("created", item.CreatedAt); await command.ExecuteNonQueryAsync(ct);
            await using var equip = new NpgsqlCommand("UPDATE astra_evolution_profile SET active_item=@item,active_skill=@skill,pet=@pet,updated_at=now() WHERE id=1", connection, transaction);
            equip.Parameters.AddWithValue("item", item.Name); equip.Parameters.AddWithValue("skill", item.Skill);
            equip.Parameters.AddWithValue("pet", AstraEvolutionPolicy.PetFor(item.Skill)); await equip.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
        return item;
    }

    public async Task<ResearchSession> CreateResearchSessionAsync(Guid workspaceId, string projectId, string traceId, IReadOnlyCollection<string> keywords, Guid? retryOf = null, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(traceId) || keywords.Count == 0) throw new ArgumentException("Research scope, trace and keywords are required.");
        var now = DateTimeOffset.UtcNow; var id = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("INSERT INTO astra_research_sessions(id,workspace_id,project_id,trace_id,keywords,state,created_at,updated_at,retry_of) VALUES(@id,@workspace,@project,@trace,@keywords,'queued',@created,@updated,@retry)", connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId.Trim()); command.Parameters.AddWithValue("trace", traceId.Trim()); command.Parameters.AddWithValue("keywords", System.Text.Json.JsonSerializer.Serialize(keywords)); command.Parameters.AddWithValue("created", now); command.Parameters.AddWithValue("updated", now); command.Parameters.AddWithValue("retry", (object?)retryOf ?? DBNull.Value); await command.ExecuteNonQueryAsync(ct);
        return new ResearchSession(id, workspaceId, projectId.Trim(), traceId.Trim(), keywords.ToList(), ResearchSessionState.queued, 0, null, null, now, now, retryOf);
    }

    public async Task<ResearchSession?> UpdateResearchSessionAsync(Guid id, ResearchSessionState state, int signalCount, string? conclusion = null, string? error = null, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("UPDATE astra_research_sessions SET state=@state,signal_count=@count,conclusion=@conclusion,error=@error,updated_at=@updated WHERE id=@id RETURNING id,workspace_id,project_id,trace_id,keywords,state,signal_count,conclusion,error,created_at,updated_at,retry_of", connection);
        command.Parameters.AddWithValue("id", id); command.Parameters.AddWithValue("state", state.ToString()); command.Parameters.AddWithValue("count", signalCount); command.Parameters.AddWithValue("conclusion", (object?)conclusion ?? DBNull.Value); command.Parameters.AddWithValue("error", (object?)error ?? DBNull.Value); command.Parameters.AddWithValue("updated", DateTimeOffset.UtcNow);
        await using var reader = await command.ExecuteReaderAsync(ct); return await reader.ReadAsync(ct) ? ReadSession(reader) : null;
    }

    public async Task<IReadOnlyList<ResearchSession>> ListResearchSessionsAsync(Guid workspaceId, string projectId, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString); await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT id,workspace_id,project_id,trace_id,keywords,state,signal_count,conclusion,error,created_at,updated_at,retry_of FROM astra_research_sessions WHERE workspace_id=@workspace AND project_id=@project ORDER BY created_at DESC", connection); command.Parameters.AddWithValue("workspace", workspaceId); command.Parameters.AddWithValue("project", projectId.Trim());
        await using var reader = await command.ExecuteReaderAsync(ct); var result = new List<ResearchSession>(); while (await reader.ReadAsync(ct)) result.Add(ReadSession(reader)); return result;
    }

    private static ResearchSession ReadSession(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3), System.Text.Json.JsonSerializer.Deserialize<string[]>(reader.GetString(4)) ?? [], Enum.Parse<ResearchSessionState>(reader.GetString(5)), reader.GetInt32(6), reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetFieldValue<DateTimeOffset>(9), reader.GetFieldValue<DateTimeOffset>(10), reader.IsDBNull(11) ? null : reader.GetGuid(11));

    private static async Task<AstraEvolutionProfile> ReadProfileAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken ct, bool forUpdate = false)
    {
        await using var command = new NpgsqlCommand($"SELECT level,xp,stage,active_skill,pet,active_item,updated_at FROM astra_evolution_profile WHERE id=1{(forUpdate ? " FOR UPDATE" : "")}", connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return AstraEvolutionProfile.CreateDefault();
        return new AstraEvolutionProfile(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetFieldValue<DateTimeOffset>(6));
    }
}
