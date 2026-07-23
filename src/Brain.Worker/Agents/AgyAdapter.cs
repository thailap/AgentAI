using System.Diagnostics;
using Brain.Application.Policies;

namespace Brain.Worker.Agents;

public enum AgentKind { Agy, Codex }

public interface IAgentKindAdapter
{
    AgentKind Kind { get; }
}

public sealed record AgyExecutionRequest(string TaskId, string Payload, string? WorkspaceRoot = null);
public sealed record AgyExecution(string ExecutionId, string TaskId);
public sealed record AgyEvent(string ExecutionId, string Kind, string Message, DateTimeOffset At);
public sealed record AgyArtifact(string Name, string ContentType, byte[] Content);
public sealed record AgyExecutionStatus(string ExecutionId, string Status, DateTimeOffset LastHeartbeat);

public interface IAgyAdapter : IAgentKindAdapter
{
    IReadOnlyCollection<string> GetCapabilities();
    Task<AgyExecution> StartExecutionAsync(AgyExecutionRequest request, CancellationToken ct = default);
    IAsyncEnumerable<AgyEvent> StreamEventsAsync(string executionId, CancellationToken ct = default);
    Task CancelExecutionAsync(string executionId, CancellationToken ct = default);
    Task<IReadOnlyCollection<AgyArtifact>> CollectArtifactsAsync(string executionId, CancellationToken ct = default);
    Task ReportHeartbeatAsync(string executionId, CancellationToken ct = default);
    Task<AgyExecutionStatus> GetStatusAsync(string executionId, CancellationToken ct = default);
}

/// Runs the configured local Antigravity CLI.
public sealed record AgyRunnerOptions
{
    public bool Enabled { get; init; }
    public string ExecutablePath { get; init; } = string.Empty;
    public string WorkspaceRoot { get; init; } = string.Empty;
    public string AllowedWorkspaceRoot { get; init; } = string.Empty;
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(5);
    /// <summary>Long-running source/code/build/test tasks get a separate budget.</summary>
    public TimeSpan CodeTimeout { get; init; } = TimeSpan.FromMinutes(30);
    /// <summary>Starts an isolated AGY conversation instead of inheriting an ambiguous prior session.</summary>
    public bool FastMode { get; init; }
    /// <summary>Optional model selected for this local AGY invocation.</summary>
    public string? Model { get; init; }
}

public static class AgyCliArguments
{
    public static IReadOnlyList<string> Build(AgyRunnerOptions options, string prompt)
        => Build(options, options.WorkspaceRoot, prompt);

    public static IReadOnlyList<string> Build(AgyRunnerOptions options, string workspaceRoot, string prompt)
    {
        var arguments = new List<string> { "--print" };
        if (options.FastMode) arguments.Add("--new-project");
        if (!string.IsNullOrWhiteSpace(workspaceRoot))
            arguments.AddRange(["--add-dir", workspaceRoot]);
        if (!string.IsNullOrWhiteSpace(options.Model)) arguments.AddRange(["--model", options.Model]);
        var permissionApproved = PermissionManifest.IsApproved(prompt);
        if (permissionApproved) arguments.Add("--dangerously-skip-permissions");
        arguments.AddRange(["--mode", "accept-edits"]);
        // The approval is explicit and scoped to this task. Do not append
        // --sandbox after --dangerously-skip-permissions: AGY treats the last
        // sandbox flag as authoritative and would prompt again in headless mode.
        if (!permissionApproved) arguments.Add("--sandbox");
        arguments.AddRange(["--prompt", prompt]);
        return arguments;
    }
}

/// <summary>Fails closed: only an explicit dispatcher decision can grant Codex write execution.</summary>
public static class AstraConversationRouting
{
    public static bool RequiresCodex(string? dispatcherResponse) =>
        dispatcherResponse?.TrimStart().StartsWith("ROUTE: CODEX", StringComparison.OrdinalIgnoreCase) == true;

    public static bool RequiresBrowserControl(string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt)) return false;
        var text = prompt.Trim().ToLowerInvariant();
        var browserSignals = new[] { "youtube", "spotify", "website", "web ", "trinh duyet", "tr\u00ecnh duy\u1ec7t", "m\u1edf nh\u1ea1c", "ph\u00e1t nh\u1ea1c", "mo nhac", "phat nhac", "play music", "m\u1edf trang", "mo trang", "click", "b\u00e1m n\u00fat", "\u0111\u00e1ng nh\u1eadp", "dang nhap" };
        return browserSignals.Any(text.Contains);
    }
}

public sealed class LocalAgyAdapter(AgyRunnerOptions options) : IAgyAdapter
{
    public static TimeSpan ResolveTimeout(AgyRunnerOptions options, string payload)
    {
        var text = payload ?? string.Empty;
        var codeSignals = new[] { "source", "code", "build", "test", "compile", "debug", "fix", "s\u1eeda", "n\u0103ng c\u1ea5p", "tri\u1ec3n khai", "repo", "brd" };
        return codeSignals.Any(signal => text.Contains(signal, StringComparison.OrdinalIgnoreCase)) ? options.CodeTimeout : options.Timeout;
    }
    private sealed class State(string taskId, string payload)
    {
        public string TaskId { get; } = taskId;
        public string Payload { get; } = payload;
        public string Status { get; set; } = "running";
        public DateTimeOffset Heartbeat { get; set; } = DateTimeOffset.UtcNow;
        public List<AgyEvent> Events { get; } = [];
        public byte[] Result { get; set; } = [];
    }

    private readonly Dictionary<string, State> _states = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public AgentKind Kind => AgentKind.Agy;

    public IReadOnlyCollection<string> GetCapabilities() => ["execution", "events", "artifacts", "heartbeat", "cancellation"];

    public async Task<AgyExecution> StartExecutionAsync(AgyExecutionRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var id = Guid.NewGuid().ToString("N");
        var state = new State(request.TaskId, request.Payload);
        state.Events.Add(new(id, "started", "Local execution started", DateTimeOffset.UtcNow));
        var workspaceRoot = request.WorkspaceRoot ?? options.WorkspaceRoot;
        var allowedRoot = string.IsNullOrWhiteSpace(options.AllowedWorkspaceRoot) ? options.WorkspaceRoot : options.AllowedWorkspaceRoot;
        if (!options.Enabled || !File.Exists(options.ExecutablePath) || !Directory.Exists(workspaceRoot) || !PathPolicy.IsWithin(allowedRoot, workspaceRoot))
        {
            state.Status = "failed";
            state.Result = "AGY CLI is not configured for this workspace."u8.ToArray();
            state.Events.Add(new(id, "failed", "AGY CLI is not configured.", DateTimeOffset.UtcNow));
        }
        else
        {
            using var process = new Process { StartInfo = new ProcessStartInfo(options.ExecutablePath) { WorkingDirectory = workspaceRoot, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8, UseShellExecute = false, CreateNoWindow = true } };
            foreach (var argument in AgyCliArguments.Build(options, workspaceRoot, request.Payload)) process.StartInfo.ArgumentList.Add(argument);
            process.Start();
            var executionTimeout = ResolveTimeout(options, request.Payload);
            using var timeout = new CancellationTokenSource(executionTimeout);
            using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
            // The process wait is cancellable. Keep stream reads uncancelled so output
            // can drain after a timeout kills the process instead of throwing here.
            var stdout = process.StandardOutput.ReadToEndAsync(); var stderr = process.StandardError.ReadToEndAsync();
            var timedOut = false;
            try
            {
                await process.WaitForExitAsync(waitCancellation.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                timedOut = true;
                KillProcessTree(process);
                await process.WaitForExitAsync(CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
                KillProcessTree(process);
                await process.WaitForExitAsync(CancellationToken.None);
                throw;
            }
            var output = await stdout; var error = await stderr;
            state.Status = !timedOut && process.ExitCode == 0 ? "completed" : "failed";
            state.Result = System.Text.Encoding.UTF8.GetBytes(timedOut
                ? $"AGY CLI timed out after {executionTimeout}."
                : string.IsNullOrWhiteSpace(output) ? error : output);
            state.Events.Add(new(id, state.Status, timedOut
                ? "AGY CLI timed out."
                : state.Status == "completed" ? "AGY CLI completed." : "AGY CLI failed.", DateTimeOffset.UtcNow));
        }
        lock (_gate) _states[id] = state;
        return new AgyExecution(id, request.TaskId);
    }

    private static void KillProcessTree(Process process)
    {
        if (!process.HasExited)
        {
            process.Kill(entireProcessTree: true);
        }
    }

    public async IAsyncEnumerable<AgyEvent> StreamEventsAsync(string executionId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        AgyEvent[] events;
        lock (_gate) events = _states.TryGetValue(executionId, out var state) ? [.. state.Events] : [];
        foreach (var item in events) { ct.ThrowIfCancellationRequested(); yield return item; await Task.Yield(); }
    }

    public Task CancelExecutionAsync(string executionId, CancellationToken ct = default)
    { ct.ThrowIfCancellationRequested(); lock (_gate) if (_states.TryGetValue(executionId, out var s)) s.Status = "cancelled"; return Task.CompletedTask; }

    public Task<IReadOnlyCollection<AgyArtifact>> CollectArtifactsAsync(string executionId, CancellationToken ct = default)
    { ct.ThrowIfCancellationRequested(); lock (_gate) return Task.FromResult<IReadOnlyCollection<AgyArtifact>>(_states.TryGetValue(executionId, out var state) ? [new("result.txt", "text/plain", state.Result)] : []); }

    public Task ReportHeartbeatAsync(string executionId, CancellationToken ct = default)
    { ct.ThrowIfCancellationRequested(); lock (_gate) if (_states.TryGetValue(executionId, out var s)) s.Heartbeat = DateTimeOffset.UtcNow; return Task.CompletedTask; }

    public Task<AgyExecutionStatus> GetStatusAsync(string executionId, CancellationToken ct = default)
    { ct.ThrowIfCancellationRequested(); lock (_gate) { var s = _states[executionId]; return Task.FromResult(new AgyExecutionStatus(executionId, s.Status, s.Heartbeat)); } }
}





