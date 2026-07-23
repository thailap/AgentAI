using System.Diagnostics;
using System.Text.RegularExpressions;
using Brain.Application.Policies;

namespace Brain.Worker.Agents;

public sealed record LocalCodexRunnerOptions
{
    public bool Enabled { get; init; }
    public string ExecutablePath { get; init; } = string.Empty;
    public IReadOnlyCollection<string> AllowedExecutables { get; init; } = [];
    public string AllowedWorkspaceRoot { get; init; } = string.Empty;
    public string WorkspaceRoot { get; init; } = string.Empty;
    public string ArtifactRoot { get; init; } = string.Empty;
    public TimeSpan Timeout { get; init; } = TimeSpan.Zero;
    public string SandboxMode { get; init; } = "workspace-write";
    public bool TrustedLocalAutomation { get; init; }
    /// <summary>Runs chat turns without loading personal plugins, memories, or persisted thread state.</summary>
    public bool FastMode { get; init; }
    /// <summary>Optional explicit model for the local CLI runner.</summary>
    public string? Model { get; init; }
}

public sealed record LocalCodexCliCommand(
    string ExecutablePath,
    string WorkingDirectory,
    IReadOnlyList<string> Arguments,
    string Prompt,
    IReadOnlyDictionary<string, string> Environment);

public sealed record LocalCodexCliProcessResult(int ExitCode, string StandardOutput, string StandardError);

public interface ILocalCodexCliProcess
{
    Task<LocalCodexCliProcessResult> ExecuteAsync(LocalCodexCliCommand command, CancellationToken ct);
}

public interface ICodexArtifactSink
{
    Task<string> WriteReportAsync(string runId, string report, CancellationToken ct);
}

public sealed class FileSystemCodexArtifactSink(string artifactRoot) : ICodexArtifactSink
{
    private readonly string _artifactRoot = PathPolicy.Resolve(artifactRoot);

    public async Task<string> WriteReportAsync(string runId, string report, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(runId)) throw new ArgumentException("Run id is required.", nameof(runId));
        var fileName = $"codex-{runId}.report.txt";
        var fullPath = Path.GetFullPath(Path.Combine(_artifactRoot, fileName));
        if (!IsWithin(_artifactRoot, fullPath)) throw new CodexRunnerUnavailableException("Codex artifact path resolves outside the configured artifact root.");
        Directory.CreateDirectory(_artifactRoot);
        await File.WriteAllTextAsync(fullPath, report, ct);
        return Path.GetRelativePath(_artifactRoot, fullPath).Replace('\\', '/');
    }

    private static bool IsWithin(string root, string candidate) => PathPolicy.IsWithin(root, candidate);
}

public sealed class SystemLocalCodexCliProcess : ILocalCodexCliProcess
{
    public async Task<LocalCodexCliProcessResult> ExecuteAsync(LocalCodexCliCommand command, CancellationToken ct)
    {
        var startInfo = new ProcessStartInfo(command.ExecutablePath)
        {
            WorkingDirectory = command.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
            CreateNoWindow = true
        };
        foreach (var argument in command.Arguments) startInfo.ArgumentList.Add(argument);
        startInfo.Environment.Clear();
        foreach (var (key, value) in command.Environment) startInfo.Environment[key] = value;

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start()) throw new CodexRunnerUnavailableException("Configured Codex executable could not be started.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            await process.WaitForExitAsync(CancellationToken.None);
            await Task.WhenAll(stdout, stderr);
            throw;
        }
        return new LocalCodexCliProcessResult(process.ExitCode, await stdout, await stderr);
    }
}

public sealed class LocalCodexCliRunner : ILocalCodexRunner
{
    private sealed record RunState(LocalCodexRunResult Result, IReadOnlyCollection<LocalCodexRunnerEvent> Events);
    private readonly LocalCodexRunnerOptions _options;
    private readonly ILocalCodexCliProcess _process;
    private readonly ICodexArtifactSink _artifacts;
    private readonly Dictionary<string, RunState> _runs = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private readonly string? _validationError;

    public LocalCodexCliRunner(LocalCodexRunnerOptions options, ILocalCodexCliProcess process, ICodexArtifactSink? artifacts = null)
    {
        _options = options;
        _process = process;
        _validationError = Validate(options);
        _artifacts = artifacts ?? (_validationError is null
            ? new FileSystemCodexArtifactSink(PathPolicy.Resolve(options.ArtifactRoot))
            : new UnavailableCodexArtifactSink());
    }

    public bool IsConfigured => _validationError is null;
    public string? ConfigurationError => _validationError;

    public void EnsureConfigured()
    {
        if (!IsConfigured) throw new CodexRunnerUnavailableException(_validationError!);
    }

    public async Task<LocalCodexRun> SubmitAsync(CodexRunRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        EnsureConfigured();
        var runId = Guid.NewGuid().ToString("N");
        var started = DateTimeOffset.UtcNow;
        var events = new List<LocalCodexRunnerEvent> { new("started", "Configured local Codex CLI started.", started) };
        LocalCodexCliProcessResult processResult;
        string status;
        string report;

        using var timeout = new CancellationTokenSource(_options.Timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            processResult = await _process.ExecuteAsync(new LocalCodexCliCommand(
                PathPolicy.Resolve(_options.ExecutablePath),
                PathPolicy.Resolve(_options.WorkspaceRoot),
                BuildArguments(request.Payload),
                request.Payload,
                SanitizedEnvironment()), linked.Token);
            status = processResult.ExitCode == 0 ? "completed" : "failed";
            report = Redact($"exit-code={processResult.ExitCode}\nstdout={processResult.StandardOutput}\nstderr={processResult.StandardError}");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            status = "failed";
            report = "Codex CLI execution timed out. Output was not retained.";
        }
        catch (Exception ex)
        {
            status = "failed";
            report = Redact($"Codex CLI execution failed: {ex.Message}");
        }

        var evidence = await _artifacts.WriteReportAsync(runId, report, ct);
        events.Add(new(status == "completed" ? "completed" : "failed", "Codex CLI report collected; Codex approval remains required.", DateTimeOffset.UtcNow));
        lock (_gate) _runs.Add(runId, new(new(status, report, [evidence]), events));
        return new LocalCodexRun(runId);
    }

    public async IAsyncEnumerable<LocalCodexRunnerEvent> StreamEventsAsync(string runId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        RunState state;
        lock (_gate) state = _runs.TryGetValue(runId, out var found) ? found : throw new KeyNotFoundException("Codex run was not found.");
        foreach (var item in state.Events)
        {
            ct.ThrowIfCancellationRequested();
            yield return item;
            await Task.Yield();
        }
    }

    public Task<LocalCodexRunResult> CollectResultAsync(string runId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate) return Task.FromResult(_runs.TryGetValue(runId, out var state) ? state.Result : throw new KeyNotFoundException("Codex run was not found."));
    }

    private static string? Validate(LocalCodexRunnerOptions options)
    {
        if (!options.Enabled) return "Local Codex runner is disabled.";
        if (options.Timeout <= TimeSpan.Zero) return "Local Codex runner requires a positive timeout.";
        if (!PathPolicy.IsRegularFile(options.ExecutablePath)) return "Configured Codex executable must exist and be a regular file.";
        if (!options.AllowedExecutables.Any(x => PathPolicy.SamePath(x, options.ExecutablePath))) return "Configured Codex executable is not on the explicit allowlist.";
        if (!PathPolicy.IsExistingDirectory(options.AllowedWorkspaceRoot) || !PathPolicy.IsExistingDirectory(options.WorkspaceRoot) || !PathPolicy.IsWithin(options.AllowedWorkspaceRoot, options.WorkspaceRoot)) return "Configured Codex workspace root is outside the allowed canonical workspace root.";
        if (string.IsNullOrWhiteSpace(options.ArtifactRoot) || !Path.IsPathFullyQualified(options.ArtifactRoot) || !PathPolicy.IsWithin(options.WorkspaceRoot, options.ArtifactRoot)) return "Configured Codex artifact root is outside the controlled canonical workspace root.";
        if (options.SandboxMode is not ("read-only" or "workspace-write" or "danger-full-access")) return "Configured Codex sandbox mode is invalid.";
        if (string.Equals(options.SandboxMode, "danger-full-access", StringComparison.Ordinal) && !options.TrustedLocalAutomation) return "Host automation requires the explicit Trusted Local Automation switch.";
        return null;
    }

    private IReadOnlyList<string> BuildArguments(string payload)
    {
        var arguments = new List<string> { "exec" };
        if (_options.FastMode)
        {
            // The Portal is its own orchestrator. Loading desktop plugins, memories and
            // persisted thread state for every one-shot chat turn adds seconds of latency.
            arguments.AddRange(["--ephemeral", "--ignore-user-config", "--ignore-rules"]);
        }
        if (!string.IsNullOrWhiteSpace(_options.Model)) arguments.AddRange(["--model", _options.Model]);
        var permissionApproved = payload.Contains("permission-approved:", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(_options.SandboxMode, "danger-full-access", StringComparison.Ordinal);
        if (permissionApproved)
            arguments.Add("--dangerously-bypass-approvals-and-sandbox");
        else arguments.AddRange(["--sandbox", _options.SandboxMode]);
        arguments.AddRange(["--skip-git-repo-check", payload]);
        return arguments;
    }

    private static IReadOnlyDictionary<string, string> SanitizedEnvironment()
    {
        // Clearing the inherited process environment protects arbitrary secrets, but
        // Codex needs the Windows profile locations to load its authenticated local
        // session and runtime settings. Keep only this explicit OS allowlist.
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["NO_COLOR"] = "1",
            ["CODEX_NON_INTERACTIVE"] = "1",
            ["USERPROFILE"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ["APPDATA"] = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            ["LOCALAPPDATA"] = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        AddSystemValue(environment, "SystemRoot");
        AddSystemValue(environment, "WINDIR");
        AddSystemValue(environment, "ComSpec");
        return environment;
    }

    private static void AddSystemValue(IDictionary<string, string> environment, string key)
    {
        var value = Environment.GetEnvironmentVariable(key);
        if (!string.IsNullOrWhiteSpace(value)) environment[key] = value;
    }

    private static string Redact(string value)
    {
        value = Regex.Replace(value, "(?is)-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----.*?-----END [A-Z0-9 ]*PRIVATE KEY-----", "[REDACTED PRIVATE KEY]");
        value = Regex.Replace(value, "(?im)^(\\s*(?:proxy-)?authorization\\s*:\\s*)(?:Bearer|Basic)\\s+[^\\r\\n]+", "$1[REDACTED]");
        value = Regex.Replace(value, "(?i)\\b(Bearer|Basic)\\s+[A-Za-z0-9+/=._-]+", "$1 [REDACTED]");
        value = Regex.Replace(value, "(?i)([\\\"']?(?:api[_-]?key|token|secret|password|private[_-]?key)[\\\"']?\\s*[=:]\\s*[\\\"']?)[^\\s,}\\\"']+", "$1[REDACTED]");
        return value;
    }
}

internal sealed class UnavailableCodexArtifactSink : ICodexArtifactSink
{
    public Task<string> WriteReportAsync(string runId, string report, CancellationToken ct) => throw new CodexRunnerUnavailableException("Local Codex runner is not configured.");
}

internal static class PathPolicy
{
    public static bool IsRegularFile(string path) => Path.IsPathFullyQualified(path) && File.Exists(path) && (File.GetAttributes(path) & FileAttributes.Directory) == 0;
    public static bool IsExistingDirectory(string path) => Path.IsPathFullyQualified(path) && Directory.Exists(path);
    public static bool SamePath(string first, string second) => string.Equals(Resolve(first), Resolve(second), StringComparison.OrdinalIgnoreCase);
    public static bool IsWithin(string root, string candidate)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate) || !Path.IsPathFullyQualified(root) || !Path.IsPathFullyQualified(candidate)) return false;
        try
        {
            var canonicalRoot = Resolve(root);
            var canonicalCandidate = Resolve(candidate);
            return SamePath(canonicalRoot, canonicalCandidate) || canonicalCandidate.StartsWith(EnsureTrailingSeparator(canonicalRoot), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }
    public static string Resolve(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) throw new ArgumentException("A non-empty absolute path is required.", nameof(path));
        var full = Path.GetFullPath(path);
        var existing = full;
        while (!File.Exists(existing) && !Directory.Exists(existing))
        {
            var parent = Path.GetDirectoryName(existing);
            if (string.IsNullOrEmpty(parent) || string.Equals(parent, existing, StringComparison.OrdinalIgnoreCase)) break;
            existing = parent;
        }
        if (File.Exists(existing))
        {
            var target = new FileInfo(existing).ResolveLinkTarget(true);
            return target is null ? full : target.FullName;
        }
        if (Directory.Exists(existing))
        {
            var target = new DirectoryInfo(existing).ResolveLinkTarget(true);
            if (target is null) return full;
            return Path.Combine(target.FullName, Path.GetRelativePath(existing, full));
        }
        return full;
    }
    private static string EnsureTrailingSeparator(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
}
