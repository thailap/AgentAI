using Brain.Application.Providers;
using Npgsql;

namespace Brain.Infrastructure.Persistence;

public sealed class PostgresAgyRunnerReadinessStore(string connectionString, string runnerId = "antigravity-cli") : IAgyRunnerReadinessStore
{
    private readonly string _runnerId = runnerId;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS agy_runner_readiness (
                "RunnerId" character varying(80) PRIMARY KEY,
                "Enabled" boolean NOT NULL,
                "ExecutableAvailable" boolean NOT NULL,
                "WorkspaceAvailable" boolean NOT NULL,
                "Model" character varying(200) NULL,
                "ModelAvailable" boolean NOT NULL,
                "HeartbeatAt" timestamp with time zone NULL,
                "ObservedAt" timestamp with time zone NOT NULL,
                "ProbeRequestedAt" timestamp with time zone NULL,
                "CompletedProbeRequestedAt" timestamp with time zone NULL
            );
            ALTER TABLE agy_runner_readiness ADD COLUMN IF NOT EXISTS "ProbeRequestedAt" timestamp with time zone NULL;
            ALTER TABLE agy_runner_readiness ADD COLUMN IF NOT EXISTS "CompletedProbeRequestedAt" timestamp with time zone NULL;
            ALTER TABLE agy_runner_readiness ADD COLUMN IF NOT EXISTS "CliVersion" character varying(80) NULL;
            """, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task RecordAsync(AgyRunnerReadinessSnapshot snapshot, CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO agy_runner_readiness ("RunnerId", "Enabled", "ExecutableAvailable", "WorkspaceAvailable", "Model", "ModelAvailable", "HeartbeatAt", "ObservedAt", "CliVersion")
            VALUES (@runnerId, @enabled, @executableAvailable, @workspaceAvailable, @model, @modelAvailable,
                CASE WHEN @hasHeartbeat THEN clock_timestamp() ELSE NULL END, clock_timestamp(), @cliVersion)
            ON CONFLICT ("RunnerId") DO UPDATE SET
                "Enabled" = EXCLUDED."Enabled",
                "ExecutableAvailable" = EXCLUDED."ExecutableAvailable",
                "WorkspaceAvailable" = EXCLUDED."WorkspaceAvailable",
                "Model" = EXCLUDED."Model",
                "ModelAvailable" = EXCLUDED."ModelAvailable",
                "HeartbeatAt" = EXCLUDED."HeartbeatAt",
                "ObservedAt" = EXCLUDED."ObservedAt",
                "CliVersion" = EXCLUDED."CliVersion";
            """, connection);
        command.Parameters.AddWithValue("runnerId", _runnerId);
        command.Parameters.AddWithValue("enabled", snapshot.Enabled);
        command.Parameters.AddWithValue("executableAvailable", snapshot.ExecutableAvailable);
        command.Parameters.AddWithValue("workspaceAvailable", snapshot.WorkspaceAvailable);
        command.Parameters.AddWithValue("model", (object?)snapshot.Model ?? DBNull.Value);
        command.Parameters.AddWithValue("modelAvailable", snapshot.ModelAvailable);
        command.Parameters.AddWithValue("hasHeartbeat", snapshot.HeartbeatAt is not null);
        command.Parameters.AddWithValue("cliVersion", (object?)snapshot.CliVersion ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<AgyRunnerReadinessSnapshot?> GetAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT "Enabled", "ExecutableAvailable", "WorkspaceAvailable", "Model", "ModelAvailable", "HeartbeatAt", "ObservedAt", "CompletedProbeRequestedAt", "CliVersion", clock_timestamp()
            FROM agy_runner_readiness WHERE "RunnerId" = @runnerId;
            """, connection);
        command.Parameters.AddWithValue("runnerId", _runnerId);
        await using var reader = await command.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new AgyRunnerReadinessSnapshot(
            reader.GetBoolean(0), reader.GetBoolean(1), reader.GetBoolean(2),
            reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4),
            reader.IsDBNull(5) ? null : reader.GetFieldValue<DateTimeOffset>(5),
            reader.GetFieldValue<DateTimeOffset>(6),
            reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.GetFieldValue<DateTimeOffset>(9));
    }

    public async Task<DateTimeOffset> RequestProbeAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO agy_runner_readiness ("RunnerId", "Enabled", "ExecutableAvailable", "WorkspaceAvailable", "Model", "ModelAvailable", "HeartbeatAt", "ObservedAt", "ProbeRequestedAt")
            VALUES (@runnerId, FALSE, FALSE, FALSE, NULL, FALSE, NULL, clock_timestamp(), clock_timestamp())
            ON CONFLICT ("RunnerId") DO UPDATE SET "ProbeRequestedAt" = clock_timestamp()
            RETURNING "ProbeRequestedAt";
            """, connection);
        command.Parameters.AddWithValue("runnerId", _runnerId);
        return ToOffset(await command.ExecuteScalarAsync(ct))
            ?? throw new InvalidOperationException("agy_runner_readiness RETURNING ProbeRequestedAt was null.");
    }

    // Npgsql maps "timestamp with time zone" columns to DateTime (Kind=Utc), so an
    // unboxing cast straight to DateTimeOffset throws InvalidCastException. Accept
    // either shape and normalise to a UTC-anchored offset.
    private static DateTimeOffset? ToOffset(object? value) => value switch
    {
        null or DBNull => null,
        DateTimeOffset dto => dto,
        DateTime dt => new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Utc)),
        _ => null
    };

    public async Task<DateTimeOffset?> GetProbeRequestedAtAsync(CancellationToken ct = default)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT \"ProbeRequestedAt\" FROM agy_runner_readiness WHERE \"RunnerId\"=@runnerId", connection);
        command.Parameters.AddWithValue("runnerId", _runnerId);
        var result = await command.ExecuteScalarAsync(ct);
        return ToOffset(result);
    }

    public async Task CompleteProbeAsync(AgyRunnerReadinessSnapshot snapshot, DateTimeOffset requestedAt, CancellationToken ct = default)
    {
        await RecordAsync(snapshot, ct);
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            UPDATE agy_runner_readiness
            SET "CompletedProbeRequestedAt"=@requestedAt,
                "ProbeRequestedAt"=CASE WHEN "ProbeRequestedAt" <= @requestedAt THEN NULL ELSE "ProbeRequestedAt" END,
                "ObservedAt"=clock_timestamp()
            WHERE "RunnerId"=@runnerId;
            """, connection);
        command.Parameters.AddWithValue("runnerId", _runnerId);
        command.Parameters.AddWithValue("requestedAt", requestedAt);
        await command.ExecuteNonQueryAsync(ct);
    }
}
