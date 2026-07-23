using Brain.Worker.Agents;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class AgyAdapterTests
{
    [Theory]
    [InlineData("sửa source code, chạy build và test", 30)]
    [InlineData("audit BRD và triển khai chức năng", 30)]
    [InlineData("trả lời ngắn gọn tình trạng hệ thống", 5)]
    public void Code_tasks_use_longer_timeout(string prompt, int minutes)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutes), LocalAgyAdapter.ResolveTimeout(new AgyRunnerOptions(), prompt));
    }
    [Fact]
    public void Capabilities_are_explicit_and_do_not_include_shell()
    {
        var adapter = new LocalAgyAdapter(new AgyRunnerOptions());
        var capabilities = adapter.GetCapabilities();
        Assert.Contains("execution", capabilities);
        Assert.DoesNotContain("shell", capabilities);
    }

    [Fact]
    public void Fast_mode_starts_a_new_flash_session_without_resuming_prior_context()
    {
        var arguments = AgyCliArguments.Build(new AgyRunnerOptions
        {
            FastMode = true,
            WorkspaceRoot = @"D:\Project\AGGROW\AGENTAI",
            Model = "Gemini 3.5 Flash (Low)"
        }, "Reply exactly: AGY_FLASH_OK");

        Assert.Equal(
            ["--print", "--new-project", "--add-dir", @"D:\Project\AGGROW\AGENTAI", "--model", "Gemini 3.5 Flash (Low)", "--mode", "accept-edits", "--sandbox", "--prompt", "Reply exactly: AGY_FLASH_OK"],
            arguments);
    }

    [Fact]
    public void Approved_unsandboxed_task_does_not_reenable_sandbox()
    {
        var arguments = AgyCliArguments.Build(new AgyRunnerOptions { FastMode = true },
            "Inspect safely\npermission-approved:unsandboxed");

        Assert.Equal(
            ["--print", "--new-project", "--dangerously-skip-permissions", "--mode", "accept-edits", "--prompt", "Inspect safely\npermission-approved:unsandboxed"],
            arguments);
        Assert.DoesNotContain("--sandbox", arguments);
    }

    [Theory]
    [InlineData("ROUTE: CODEX\nPlan: inspect and change the source.", true)]
    [InlineData("ROUTE: AGY\nChào bạn, tôi sẽ giải thích ngay.", false)]
    [InlineData("unstructured response", false)]
    public void Astra_route_parser_only_delegates_explicit_code_routes_to_codex(string response, bool expected)
    {
        Assert.Equal(expected, AstraConversationRouting.RequiresCodex(response));
    }

    [Theory]
    [InlineData("MỞ NHẠC ĐI", true)]
    [InlineData("Mở YouTube tìm Lofi Girl", true)]
    [InlineData("Mở source AGENTAI và chạy test", false)]
    [InlineData("Tóm tắt Wiki project", false)]
    public void Astra_detects_browser_intents_before_dispatcher(string prompt, bool expected)
    {
        Assert.Equal(expected, AstraConversationRouting.RequiresBrowserControl(prompt));
    }

    [Fact]
    public async Task Local_adapter_runs_and_streams_events_and_artifacts()
    {
        var adapter = new LocalAgyAdapter(new AgyRunnerOptions());
        var execution = await adapter.StartExecutionAsync(new AgyExecutionRequest("task-1", "payload"));
        var events = new List<AgyEvent>();
        await foreach (var item in adapter.StreamEventsAsync(execution.ExecutionId)) events.Add(item);
        Assert.Contains(events, e => e.Kind == "started");
        Assert.Contains(events, e => e.Kind == "failed");
        Assert.NotEmpty(await adapter.CollectArtifactsAsync(execution.ExecutionId));
    }

    [Fact]
    public async Task Cancel_marks_execution_cancelled_and_heartbeat_is_reported()
    {
        var adapter = new LocalAgyAdapter(new AgyRunnerOptions());
        var execution = await adapter.StartExecutionAsync(new AgyExecutionRequest("task-2", "payload"));
        await adapter.CancelExecutionAsync(execution.ExecutionId);
        Assert.Equal("cancelled", (await adapter.GetStatusAsync(execution.ExecutionId)).Status);
        await adapter.ReportHeartbeatAsync(execution.ExecutionId);
    }

    [Fact]
    public async Task Local_adapter_times_out_and_kills_the_process_tree()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), $"agy-adapter-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testDirectory);
        var markerPath = Path.Combine(testDirectory, "child-survived.txt");

        try
        {
            var executableName = OperatingSystem.IsWindows() ? "AgyTestProcess.exe" : "AgyTestProcess";
            var adapter = new LocalAgyAdapter(new AgyRunnerOptions
            {
                Enabled = true,
                ExecutablePath = Path.Combine(AppContext.BaseDirectory, executableName),
                WorkspaceRoot = testDirectory,
                Timeout = TimeSpan.FromMilliseconds(200)
            });

            var execution = await adapter.StartExecutionAsync(new AgyExecutionRequest("task-timeout", markerPath));

            Assert.Equal("failed", (await adapter.GetStatusAsync(execution.ExecutionId)).Status);
            await Task.Delay(TimeSpan.FromSeconds(3));
            Assert.False(File.Exists(markerPath), "The child process survived the adapter timeout.");
        }
        finally
        {
            Directory.Delete(testDirectory, recursive: true);
        }
    }
}
