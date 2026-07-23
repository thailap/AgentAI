using Brain.Worker.Agents;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class LocalCodexCliRunnerTests
{
    [Fact]
    public void Runner_is_not_configured_when_executable_is_not_on_the_explicit_allowlist()
    {
        using var layout = new RunnerLayout();
        var runner = new LocalCodexCliRunner(layout.Options(executable: layout.OtherExecutable), new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Contains("allowlist", runner.ConfigurationError!, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<CodexRunnerUnavailableException>(() => runner.EnsureConfigured());
    }

    [Fact]
    public void Runner_is_disabled_by_default_and_exposes_only_a_safe_diagnostic()
    {
        var runner = new LocalCodexCliRunner(new LocalCodexRunnerOptions(), new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Equal("Local Codex runner is disabled.", runner.ConfigurationError);
        Assert.DoesNotContain("key", runner.ConfigurationError!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Runner_rejects_a_workspace_root_outside_the_allowed_root()
    {
        using var layout = new RunnerLayout();
        var runner = new LocalCodexCliRunner(layout.Options(workspaceRoot: layout.OutsideWorkspace), new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Throws<CodexRunnerUnavailableException>(() => runner.EnsureConfigured());
    }

    [Fact]
    public void Runner_rejects_an_artifact_root_outside_the_controlled_workspace()
    {
        using var layout = new RunnerLayout();
        var options = layout.Options() with { ArtifactRoot = Path.Combine(layout.AllowedRoot, "other", "artifacts") };
        var runner = new LocalCodexCliRunner(options, new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Throws<CodexRunnerUnavailableException>(() => runner.EnsureConfigured());
    }

    [Fact]
    public async Task Runner_cancels_the_cli_when_the_caller_cancels()
    {
        using var layout = new RunnerLayout();
        using var cancellation = new CancellationTokenSource();
        var process = new RecordingProcess(waitForCancellation: true);
        var runner = new LocalCodexCliRunner(layout.Options(), process, new MemoryArtifactSink());
        var submission = runner.SubmitAsync(Request(), cancellation.Token);
        await process.StartedSignal.Task;
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submission);

        Assert.True(process.Started);
        Assert.True(process.ObservedCancellation);
    }

    [Fact]
    public async Task Runner_marks_timeout_as_failed_and_collects_a_redacted_report()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess(waitForCancellation: true);
        var runner = new LocalCodexCliRunner(layout.Options(timeout: TimeSpan.FromMilliseconds(10)), process, new MemoryArtifactSink());

        var run = await runner.SubmitAsync(Request());
        var result = await runner.CollectResultAsync(run.RunId);

        Assert.True(process.Started);
        Assert.True(process.ObservedCancellation);
        Assert.Equal("failed", result.Status);
        Assert.DoesNotContain("super-secret-token", result.Report, StringComparison.Ordinal);
        Assert.Contains("timed out", result.Report, StringComparison.OrdinalIgnoreCase);
        Assert.Single(result.EvidenceReferences);
    }

    [Fact]
    public async Task Runner_sanitizes_environment_and_never_reports_an_automatic_pass()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess();
        var runner = new LocalCodexCliRunner(layout.Options(), process, new MemoryArtifactSink());

        var run = await runner.SubmitAsync(Request());
        var result = await runner.CollectResultAsync(run.RunId);

        Assert.DoesNotContain("OPENAI_API_KEY", process.Command!.Environment.Keys, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(["exec", "--sandbox", "workspace-write", "--skip-git-repo-check", "Implement safely"], process.Command.Arguments);
        Assert.DoesNotContain("super-secret-token", result.Report, StringComparison.Ordinal);
        Assert.Equal("completed", result.Status);
    }

    [Fact]
    public void Runner_rejects_host_automation_without_an_explicit_trusted_local_switch()
    {
        using var layout = new RunnerLayout();
        var options = layout.Options() with { SandboxMode = "danger-full-access" };
        var runner = new LocalCodexCliRunner(options, new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Contains("trusted local automation", runner.ConfigurationError!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Runner_uses_the_explicit_host_automation_argument_only_when_trusted()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess();
        var options = layout.Options() with { SandboxMode = "danger-full-access", TrustedLocalAutomation = true };
        var runner = new LocalCodexCliRunner(options, process, new MemoryArtifactSink());

        await runner.SubmitAsync(Request());

        Assert.Equal(["exec", "--dangerously-bypass-approvals-and-sandbox", "--skip-git-repo-check", "Implement safely"], process.Command!.Arguments);
    }

    [Fact]
    public async Task Runner_uses_the_explicit_permission_approved_unsandboxed_argument_when_payload_contains_approval()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess();
        var runner = new LocalCodexCliRunner(layout.Options(), process, new MemoryArtifactSink());

        var req = Request() with { Payload = "Implement safely\npermission-approved:unsandboxed" };
        await runner.SubmitAsync(req);

        Assert.Equal(["exec", "--dangerously-bypass-approvals-and-sandbox", "--skip-git-repo-check", "Implement safely\npermission-approved:unsandboxed"], process.Command!.Arguments);
    }

    [Fact]
    public async Task Runner_fast_mode_uses_an_ephemeral_minimal_cli_session()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess();
        var options = layout.Options() with { FastMode = true, Model = "gpt-5.6-sol" };
        var runner = new LocalCodexCliRunner(options, process, new MemoryArtifactSink());

        await runner.SubmitAsync(Request());

        Assert.Equal(
            ["exec", "--ephemeral", "--ignore-user-config", "--ignore-rules", "--model", "gpt-5.6-sol", "--sandbox", "workspace-write", "--skip-git-repo-check", "Implement safely"],
            process.Command!.Arguments);
    }

    [Fact]
    public async Task Runner_preserves_the_safe_windows_profile_environment_required_by_the_local_cli()
    {
        using var layout = new RunnerLayout();
        var process = new RecordingProcess();
        var runner = new LocalCodexCliRunner(layout.Options(), process, new MemoryArtifactSink());

        await runner.SubmitAsync(Request());

        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), process.Command!.Environment["USERPROFILE"]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), process.Command.Environment["APPDATA"]);
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), process.Command.Environment["LOCALAPPDATA"]);
        Assert.DoesNotContain("OPENAI_API_KEY", process.Command.Environment.Keys, StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("{\"apiKey\":\"super-secret-token\",\"nested\":{\"token\":\"another-secret\"}}")]
    [InlineData("Authorization: Bearer super-secret-token\nProxy-Authorization: Basic YWJjOjEyMw==")]
    public async Task Runner_redacts_structured_and_multiline_secrets_before_artifact_collection(string output)
    {
        using var layout = new RunnerLayout();
        var artifacts = new CapturingArtifactSink();
        var runner = new LocalCodexCliRunner(layout.Options(), new RecordingProcess(output), artifacts);

        await runner.SubmitAsync(Request());

        Assert.DoesNotContain("super-secret-token", artifacts.Report, StringComparison.Ordinal);
        Assert.DoesNotContain("another-secret", artifacts.Report, StringComparison.Ordinal);
        Assert.DoesNotContain("YWJjOjEyMw==", artifacts.Report, StringComparison.Ordinal);
        Assert.DoesNotContain("-----BEGIN " + "PRIVATE" + " KEY-----", artifacts.Report, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", artifacts.Report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Runner_redacts_private_key_markers_without_committing_key_material()
    {
        using var layout = new RunnerLayout();
        var artifacts = new CapturingArtifactSink();
        var begin = "-----BEGIN " + "PRIVATE" + " KEY-----";
        var end = "-----END " + "PRIVATE" + " KEY-----";
        var runner = new LocalCodexCliRunner(layout.Options(), new RecordingProcess($"password = super-secret-token\nprivate_key: {begin}\nabc\n{end}"), artifacts);
        await runner.SubmitAsync(Request());
        Assert.DoesNotContain(begin, artifacts.Report, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", artifacts.Report, StringComparison.Ordinal);
    }

    [Fact]
    public void Runner_rejects_empty_artifact_root_without_defaulting_to_current_directory()
    {
        using var layout = new RunnerLayout();
        var runner = new LocalCodexCliRunner(layout.Options() with { ArtifactRoot = string.Empty }, new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
        Assert.Throws<CodexRunnerUnavailableException>(() => runner.EnsureConfigured());
    }

    [Fact]
    public void Runner_rejects_a_workspace_link_that_escapes_the_canonical_allowed_root()
    {
        using var layout = new RunnerLayout();
        var link = Path.Combine(layout.AllowedRoot, "escape-link");
        RequireDirectoryLink(link, layout.OutsideWorkspace);
        var runner = new LocalCodexCliRunner(layout.Options(workspaceRoot: link), new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
    }

    [Fact]
    public void Runner_rejects_an_artifact_link_that_escapes_the_canonical_workspace_root()
    {
        using var layout = new RunnerLayout();
        var link = Path.Combine(layout.Workspace, "escape-artifacts");
        RequireDirectoryLink(link, layout.OutsideWorkspace);
        var runner = new LocalCodexCliRunner(layout.Options() with { ArtifactRoot = link }, new RecordingProcess(), new MemoryArtifactSink());

        Assert.False(runner.IsConfigured);
    }

    [Fact]
    public async Task System_process_cancellation_kills_the_real_process_tree_and_completes_after_drain()
    {
        if (!OperatingSystem.IsWindows()) return;
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(executable)) return;
        using var cancellation = new CancellationTokenSource();
        var process = new SystemLocalCodexCliProcess();
        var task = process.ExecuteAsync(new LocalCodexCliCommand(executable, Environment.CurrentDirectory, ["-NoProfile", "-Command", "Start-Sleep -Seconds 30"], "", new Dictionary<string, string> { ["SystemRoot"] = Environment.GetFolderPath(Environment.SpecialFolder.Windows) }), cancellation.Token);
        await Task.Delay(200);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(task.IsCompleted);
    }

    private static void RequireDirectoryLink(string link, string target)
    {
        try { Directory.CreateSymbolicLink(link, target); }
        catch (UnauthorizedAccessException) { throw Xunit.Sdk.SkipException.ForSkip("Creating a directory symlink is not permitted on this Windows host."); }
        catch (IOException) { throw Xunit.Sdk.SkipException.ForSkip("Creating a directory symlink is not available on this Windows host."); }
        catch (PlatformNotSupportedException) { throw Xunit.Sdk.SkipException.ForSkip("Directory symlinks are not supported on this host."); }
    }

    private sealed class RunnerLayout : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "brain-codex-runner-", Guid.NewGuid().ToString("N"));
        public string AllowedRoot => Path.Combine(Root, "allowed");
        public string Workspace => Path.Combine(AllowedRoot, "workspace");
        public string OutsideWorkspace => Path.Combine(Root, "outside");
        public string Executable => Environment.ProcessPath!;
        public string OtherExecutable { get; }
        public RunnerLayout()
        {
            Directory.CreateDirectory(Workspace);
            Directory.CreateDirectory(OutsideWorkspace);
            OtherExecutable = Path.Combine(Root, "other-codex.exe");
            File.Copy(Executable, OtherExecutable);
        }
        public LocalCodexRunnerOptions Options(string? executable = null, string? workspaceRoot = null, TimeSpan? timeout = null) => new()
        {
            Enabled = true, ExecutablePath = executable ?? Executable, AllowedExecutables = [Executable], AllowedWorkspaceRoot = AllowedRoot,
            WorkspaceRoot = workspaceRoot ?? Workspace, ArtifactRoot = Path.Combine(workspaceRoot ?? Workspace, "artifacts"), Timeout = timeout ?? TimeSpan.FromSeconds(5)
        };
        public void Dispose() { try { Directory.Delete(Root, true); } catch (IOException) { } }
    }

    private static CodexRunRequest Request() => new("task-1", Guid.NewGuid(), "astra", "Implement safely", []);

    private sealed class CapturingArtifactSink : ICodexArtifactSink
    {
        public string Report { get; private set; } = string.Empty;
        public Task<string> WriteReportAsync(string runId, string report, CancellationToken ct) { Report = report; return Task.FromResult("reports/test.txt"); }
    }

    /*private static LocalCodexRunnerOptions Options(string? executable = null, string? workspaceRoot = null, TimeSpan? timeout = null) => new()
    {
        Enabled = true,
        ExecutablePath = executable ?? @"C:\\tools\\codex.exe",
        AllowedExecutables = [@"C:\\tools\\codex.exe"],
        AllowedWorkspaceRoot = @"C:\\workspaces",
        WorkspaceRoot = workspaceRoot ?? @"C:\\workspaces\\astra",
        ArtifactRoot = @"C:\\workspaces\\astra\\artifacts",
        Timeout = timeout ?? TimeSpan.FromSeconds(5)
    };*/

    private sealed class RecordingProcess(string? output = null, bool waitForCancellation = false) : ILocalCodexCliProcess
    {
        public bool Started { get; private set; }
        public bool ObservedCancellation { get; private set; }
        public LocalCodexCliCommand? Command { get; private set; }
        public TaskCompletionSource StartedSignal { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<LocalCodexCliProcessResult> ExecuteAsync(LocalCodexCliCommand command, CancellationToken ct)
        {
            Started = true;
            Command = command;
            StartedSignal.TrySetResult();
            if (waitForCancellation)
            {
                try { await Task.Delay(Timeout.InfiniteTimeSpan, ct); }
                catch (OperationCanceledException) { ObservedCancellation = true; throw; }
            }

            return new(0, output ?? "completed token=super-secret-token", string.Empty);
        }
    }

    private sealed class MemoryArtifactSink : ICodexArtifactSink
    {
        public Task<string> WriteReportAsync(string runId, string report, CancellationToken ct) => Task.FromResult($"reports/{runId}.txt");
    }
}
