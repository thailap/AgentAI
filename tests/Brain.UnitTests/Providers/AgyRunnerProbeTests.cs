using Brain.Application.Providers;
using Brain.Worker.Agents;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Brain.UnitTests.Providers;

public sealed class AgyRunnerProbeTests
{
    [Fact]
    public async Task Fresh_probe_becomes_positive_only_after_host_reporter_processes_request()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agy-positive-probe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var executableName = OperatingSystem.IsWindows() ? "AgyTestProcess.exe" : "AgyTestProcess";
        var options = new AgyRunnerOptions
        {
            Enabled = true,
            ExecutablePath = Path.Combine(AppContext.BaseDirectory, executableName),
            WorkspaceRoot = directory,
            AllowedWorkspaceRoot = directory,
            Model = AgyRunnerReadiness.RequiredModel
        };
        var store = new AgyRunnerReadinessStore();
        var reporter = new AgyRunnerReadinessReporter(options, store, NullLogger<AgyRunnerReadinessReporter>.Instance);
        try
        {
            var request = new AgyRunnerProbeService(store).RequestFreshAsync(TimeSpan.FromSeconds(5));
            Assert.Null(await store.GetAsync());

            await reporter.StartAsync(CancellationToken.None);
            var result = await request;

            Assert.NotNull(result);
            Assert.Equal("agy-test 1.0.0", result!.CliVersion);
            Assert.NotNull(result.CompletedProbeRequestedAt);
        }
        finally
        {
            await reporter.StopAsync(CancellationToken.None);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Fresh_probe_returns_unavailable_when_host_worker_does_not_complete_request()
    {
        var prior = new AgyRunnerReadinessSnapshot(true, true, true, AgyRunnerReadiness.RequiredModel, true, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
        var service = new AgyRunnerProbeService(new AgyRunnerReadinessStore(prior));

        var result = await service.RequestFreshAsync(TimeSpan.FromMilliseconds(100), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Timed_out_model_probe_kills_process_tree_and_drains_output()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agy-probe-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var marker = Path.Combine(directory, "orphan.txt");
        var priorMode = Environment.GetEnvironmentVariable("AGY_TEST_MODEL_MODE");
        var priorMarker = Environment.GetEnvironmentVariable("AGY_TEST_MARKER");
        try
        {
            Environment.SetEnvironmentVariable("AGY_TEST_MODEL_MODE", "hang");
            Environment.SetEnvironmentVariable("AGY_TEST_MARKER", marker);
            var executableName = OperatingSystem.IsWindows() ? "AgyTestProcess.exe" : "AgyTestProcess";
            var options = new AgyRunnerOptions
            {
                Enabled = true,
                ExecutablePath = Path.Combine(AppContext.BaseDirectory, executableName),
                WorkspaceRoot = directory,
                AllowedWorkspaceRoot = directory,
                Model = AgyRunnerReadiness.RequiredModel
            };

            var available = await AgyRunnerReadinessProbe.HasRequiredModelAsync(options, TimeSpan.FromMilliseconds(200), CancellationToken.None);

            Assert.False(available);
            await Task.Delay(TimeSpan.FromSeconds(3));
            Assert.False(File.Exists(marker), "The model probe left an orphan child process.");
        }
        finally
        {
            Environment.SetEnvironmentVariable("AGY_TEST_MODEL_MODE", priorMode);
            Environment.SetEnvironmentVariable("AGY_TEST_MARKER", priorMarker);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Caller_cancellation_is_propagated_after_process_cleanup()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"agy-probe-cancel-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var priorMode = Environment.GetEnvironmentVariable("AGY_TEST_MODEL_MODE");
        try
        {
            Environment.SetEnvironmentVariable("AGY_TEST_MODEL_MODE", "hang");
            var executableName = OperatingSystem.IsWindows() ? "AgyTestProcess.exe" : "AgyTestProcess";
            var options = new AgyRunnerOptions
            {
                Enabled = true,
                ExecutablePath = Path.Combine(AppContext.BaseDirectory, executableName),
                WorkspaceRoot = directory,
                AllowedWorkspaceRoot = directory,
                Model = AgyRunnerReadiness.RequiredModel
            };
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                AgyRunnerReadinessProbe.HasRequiredModelAsync(options, TimeSpan.FromSeconds(10), cancellation.Token));
        }
        finally
        {
            Environment.SetEnvironmentVariable("AGY_TEST_MODEL_MODE", priorMode);
            Directory.Delete(directory, recursive: true);
        }
    }
}
