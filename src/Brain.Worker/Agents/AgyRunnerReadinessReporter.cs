using System.Diagnostics;
using Brain.Application.Providers;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Brain.Worker.Agents;

/// <summary>Publishes a safe readiness heartbeat from the Windows Host Worker to PostgreSQL.</summary>
public sealed class AgyRunnerReadinessReporter(
    AgyRunnerOptions options,
    IAgyRunnerReadinessStore store,
    ILogger<AgyRunnerReadinessReporter> log) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ProbePollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextPeriodicProbe = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var requestedAt = await store.GetProbeRequestedAtAsync(stoppingToken);
                if (requestedAt is not null)
                {
                    await store.CompleteProbeAsync(await InspectAsync(options, stoppingToken), requestedAt.Value, stoppingToken);
                    nextPeriodicProbe = DateTimeOffset.UtcNow + Interval;
                }
                else if (DateTimeOffset.UtcNow >= nextPeriodicProbe)
                {
                    await store.RecordAsync(await InspectAsync(options, stoppingToken), stoppingToken);
                    nextPeriodicProbe = DateTimeOffset.UtcNow + Interval;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "Unable to record AGY Host Worker readiness.");
            }

            try { await Task.Delay(ProbePollInterval, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    internal static async Task<AgyRunnerReadinessSnapshot> InspectAsync(AgyRunnerOptions options, CancellationToken ct)
    {
        var executableAvailable = !string.IsNullOrWhiteSpace(options.ExecutablePath) && File.Exists(options.ExecutablePath);
        var workspaceAvailable = !string.IsNullOrWhiteSpace(options.WorkspaceRoot) && Directory.Exists(options.WorkspaceRoot);
        var configuredModel = options.Model?.Trim();
        var cliVersion = executableAvailable
            ? await AgyRunnerReadinessProbe.GetVersionAsync(options, TimeSpan.FromSeconds(10), ct)
            : null;
        var modelAvailable = executableAvailable
            && workspaceAvailable
            && string.Equals(configuredModel, AgyRunnerReadiness.RequiredModel, StringComparison.Ordinal)
            && await AgyRunnerReadinessProbe.HasRequiredModelAsync(options, TimeSpan.FromSeconds(15), ct);
        DateTimeOffset? heartbeat = options.Enabled && executableAvailable && workspaceAvailable && modelAvailable
            ? DateTimeOffset.UtcNow
            : null;
        return new(options.Enabled, executableAvailable, workspaceAvailable, configuredModel, modelAvailable, heartbeat, CliVersion: cliVersion);
    }

}

public static class AgyRunnerReadinessProbe
{
    public static async Task<string?> GetVersionAsync(AgyRunnerOptions options, TimeSpan timeoutDuration, CancellationToken ct)
    {
        var result = await RunAsync(options, ["--version"], timeoutDuration, ct);
        if (result is null || result.Value.ExitCode != 0) return null;
        var version = result.Value.Stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        return version is not null
            && version.Length <= 80
            && System.Text.RegularExpressions.Regex.IsMatch(version, "^[A-Za-z0-9][A-Za-z0-9 ._+-]*$")
                ? version
                : null;
    }

    public static async Task<bool> HasRequiredModelAsync(AgyRunnerOptions options, TimeSpan timeoutDuration, CancellationToken ct)
    {
        var result = await RunAsync(options, ["models"], timeoutDuration, ct);
        return result is not null && result.Value.ExitCode == 0 && result.Value.Stdout
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(line => string.Equals(line, AgyRunnerReadiness.RequiredModel, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)?> RunAsync(
        AgyRunnerOptions options,
        IReadOnlyCollection<string> arguments,
        TimeSpan timeoutDuration,
        CancellationToken ct)
    {
        Process? process = null;
        Task<string>? stdout = null;
        Task<string>? stderr = null;
        try
        {
            process = new Process
            {
                StartInfo = new ProcessStartInfo(options.ExecutablePath)
                {
                    WorkingDirectory = options.WorkspaceRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
            if (!process.Start()) return null;
            stdout = process.StandardOutput.ReadToEndAsync();
            stderr = process.StandardError.ReadToEndAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(timeoutDuration);
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(stdout, stderr);
            return (process.ExitCode, stdout.Result, stderr.Result);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            await StopAndDrainAsync(process, stdout, stderr);
            return null;
        }
        catch (OperationCanceledException)
        {
            await StopAndDrainAsync(process, stdout, stderr);
            throw;
        }
        catch
        {
            await StopAndDrainAsync(process, stdout, stderr);
            return null;
        }
        finally { process?.Dispose(); }
    }

    private static async Task StopAndDrainAsync(Process? process, Task<string>? stdout, Task<string>? stderr)
    {
        if (process is not null)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            try { await process.WaitForExitAsync(CancellationToken.None); }
            catch (InvalidOperationException) { }
        }
        if (stdout is not null && stderr is not null)
            await Task.WhenAll(stdout, stderr);
    }
}
