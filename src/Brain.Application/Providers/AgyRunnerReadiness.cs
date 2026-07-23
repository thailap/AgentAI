namespace Brain.Application.Providers;

/// <summary>
/// Safe, host-reported state for the local Antigravity runner. Paths and command output are
/// deliberately reduced to booleans before they cross the worker/API boundary.
/// </summary>
public sealed record AgyRunnerReadinessSnapshot(
    bool Enabled,
    bool ExecutableAvailable,
    bool WorkspaceAvailable,
    string? Model,
    bool ModelAvailable,
    DateTimeOffset? HeartbeatAt,
    DateTimeOffset? ObservedAt = null,
    DateTimeOffset? CompletedProbeRequestedAt = null,
    string? CliVersion = null,
    DateTimeOffset? DatabaseNow = null);

public sealed record AgyRunnerReadinessReport(
    bool Enabled,
    bool Configured,
    bool IsReady,
    string Model,
    string Status,
    string Code,
    string Message,
    DateTimeOffset? HeartbeatAt,
    string? CliVersion = null);

public interface IAgyRunnerReadinessStore
{
    Task InitializeAsync(CancellationToken ct = default);
    Task RecordAsync(AgyRunnerReadinessSnapshot snapshot, CancellationToken ct = default);
    Task<AgyRunnerReadinessSnapshot?> GetAsync(CancellationToken ct = default);
    Task<DateTimeOffset> RequestProbeAsync(CancellationToken ct = default);
    Task<DateTimeOffset?> GetProbeRequestedAtAsync(CancellationToken ct = default);
    Task CompleteProbeAsync(AgyRunnerReadinessSnapshot snapshot, DateTimeOffset requestedAt, CancellationToken ct = default);
}

/// <summary>Non-durable readiness store for isolated API tests. Runtime uses PostgreSQL.</summary>
public sealed class AgyRunnerReadinessStore(AgyRunnerReadinessSnapshot? initial = null) : IAgyRunnerReadinessStore
{
    private AgyRunnerReadinessSnapshot? _snapshot = initial;
    private DateTimeOffset? _probeRequestedAt;
    public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
    public Task RecordAsync(AgyRunnerReadinessSnapshot snapshot, CancellationToken ct = default)
    {
        _snapshot = snapshot;
        return Task.CompletedTask;
    }
    public Task<AgyRunnerReadinessSnapshot?> GetAsync(CancellationToken ct = default) => Task.FromResult(_snapshot);
    public Task<DateTimeOffset> RequestProbeAsync(CancellationToken ct = default)
    {
        _probeRequestedAt = DateTimeOffset.UtcNow;
        return Task.FromResult(_probeRequestedAt.Value);
    }
    public Task<DateTimeOffset?> GetProbeRequestedAtAsync(CancellationToken ct = default) => Task.FromResult(_probeRequestedAt);
    public Task CompleteProbeAsync(AgyRunnerReadinessSnapshot snapshot, DateTimeOffset requestedAt, CancellationToken ct = default)
    {
        _snapshot = snapshot with { ObservedAt = DateTimeOffset.UtcNow, CompletedProbeRequestedAt = requestedAt };
        if (_probeRequestedAt <= requestedAt) _probeRequestedAt = null;
        return Task.CompletedTask;
    }
}

public sealed class AgyRunnerProbeService(IAgyRunnerReadinessStore store)
{
    public async Task<AgyRunnerReadinessSnapshot?> RequestFreshAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var requestedAt = await store.RequestProbeAsync(ct);
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (DateTimeOffset.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            var snapshot = await store.GetAsync(ct);
            if (snapshot?.CompletedProbeRequestedAt is { } completed && completed >= requestedAt)
                return snapshot;
            await Task.Delay(TimeSpan.FromMilliseconds(200), ct);
        }
        return null;
    }
}

public static class AgyRunnerReadiness
{
    public const string RequiredModel = "gemini-3.6-flash-high";
    public static readonly TimeSpan HeartbeatFreshness = TimeSpan.FromMinutes(5);

    public static AgyRunnerReadinessReport Evaluate(AgyRunnerReadinessSnapshot? snapshot, DateTimeOffset now)
    {
        if (snapshot is null)
            return Blocked(false, false, "runner_unreachable", "AGY Host Worker chưa gửi báo cáo sẵn sàng.");
        if (!snapshot.Enabled)
            return Blocked(false, false, "runner_disabled", "AGY Host Worker chưa được bật.", snapshot.CliVersion);
        if (!snapshot.ExecutableAvailable)
            return Blocked(true, false, "executable_missing", "Không tìm thấy AGY CLI trên Host Worker.", snapshot.CliVersion);
        if (!snapshot.WorkspaceAvailable)
            return Blocked(true, false, "workspace_missing", "Workspace AGY được cấu hình không khả dụng.", snapshot.CliVersion);
        if (!string.Equals(snapshot.Model, RequiredModel, StringComparison.Ordinal) || !snapshot.ModelAvailable)
            return Blocked(true, true, "model_unavailable", $"AGY yêu cầu model {RequiredModel}.", snapshot.CliVersion);
        var observedAt = snapshot.ObservedAt ?? snapshot.HeartbeatAt;
        if (observedAt is null)
            return Blocked(true, true, "heartbeat_missing", "AGY Host Worker chưa có heartbeat.", snapshot.CliVersion);
        var authoritativeNow = snapshot.DatabaseNow ?? now;
        if (authoritativeNow - observedAt.Value > HeartbeatFreshness)
            return new(true, true, false, RequiredModel, "error", "heartbeat_stale", "Heartbeat AGY Host Worker đã quá hạn.", observedAt, snapshot.CliVersion);
        return new(true, true, true, RequiredModel, "ready", "ready", "AGY Host Worker sẵn sàng.", observedAt, snapshot.CliVersion);
    }

    private static AgyRunnerReadinessReport Blocked(bool enabled, bool configured, string code, string message, string? cliVersion = null) =>
        new(enabled, configured, false, RequiredModel, "not_configured", code, message, null, cliVersion);
}
