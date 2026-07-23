using Brain.Application.Providers;
using Xunit;

namespace Brain.UnitTests.Providers;

public sealed class AgyRunnerReadinessTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 22, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Disabled_runner_is_not_configured_before_dispatch()
    {
        var readiness = AgyRunnerReadiness.Evaluate(new(false, true, true, AgyRunnerReadiness.RequiredModel, true, Now), Now);

        Assert.False(readiness.IsReady);
        Assert.Equal("runner_disabled", readiness.Code);
        Assert.Equal("not_configured", readiness.Status);
    }

    [Theory]
    [InlineData(false, true, "executable_missing")]
    [InlineData(true, false, "workspace_missing")]
    public void Missing_local_prerequisite_is_not_configured_before_dispatch(bool executableAvailable, bool workspaceAvailable, string expectedCode)
    {
        var readiness = AgyRunnerReadiness.Evaluate(new(true, executableAvailable, workspaceAvailable, AgyRunnerReadiness.RequiredModel, true, Now), Now);

        Assert.False(readiness.IsReady);
        Assert.Equal(expectedCode, readiness.Code);
        Assert.Equal("not_configured", readiness.Status);
    }

    [Fact]
    public void Wrong_model_is_rejected_without_fallback()
    {
        var readiness = AgyRunnerReadiness.Evaluate(new(true, true, true, "gemini-3.5-flash", true, Now), Now);

        Assert.False(readiness.IsReady);
        Assert.Equal("model_unavailable", readiness.Code);
        Assert.DoesNotContain("fallback", readiness.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Stale_heartbeat_is_reported_as_error()
    {
        var readiness = AgyRunnerReadiness.Evaluate(new(true, true, true, AgyRunnerReadiness.RequiredModel, true, Now, Now - TimeSpan.FromMinutes(6)), Now);

        Assert.False(readiness.IsReady);
        Assert.Equal("heartbeat_stale", readiness.Code);
        Assert.Equal("error", readiness.Status);
    }

    [Fact]
    public void PostgreSql_observed_time_controls_freshness_even_when_worker_clock_is_ahead()
    {
        var workerClock = Now + TimeSpan.FromHours(4);
        var postgresObservedAt = Now - TimeSpan.FromMinutes(6);

        var readiness = AgyRunnerReadiness.Evaluate(
            new(true, true, true, AgyRunnerReadiness.RequiredModel, true, workerClock, postgresObservedAt), Now);

        Assert.False(readiness.IsReady);
        Assert.Equal("heartbeat_stale", readiness.Code);
        Assert.Equal(postgresObservedAt, readiness.HeartbeatAt);
    }

    [Fact]
    public void Database_clock_controls_freshness_when_api_clock_is_behind()
    {
        var databaseNow = Now + TimeSpan.FromMinutes(6);
        var apiClock = Now - TimeSpan.FromHours(8);

        var readiness = AgyRunnerReadiness.Evaluate(
            new(true, true, true, AgyRunnerReadiness.RequiredModel, true, Now,
                ObservedAt: Now, CliVersion: "agy 1.4.2", DatabaseNow: databaseNow),
            apiClock);

        Assert.False(readiness.IsReady);
        Assert.Equal("heartbeat_stale", readiness.Code);
        Assert.Equal("agy 1.4.2", readiness.CliVersion);
    }
}
