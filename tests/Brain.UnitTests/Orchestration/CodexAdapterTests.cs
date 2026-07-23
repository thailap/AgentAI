using Brain.Application.Orchestration;
using Brain.Worker.Agents;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class CodexAdapterTests
{
    [Fact]
    public async Task Codex_adapter_submits_scoped_task_streams_normalized_events_and_returns_evidence_for_review()
    {
        var runner = new DeterministicRunner(isConfigured: true);
        var adapter = new CodexAdapter(runner);
        var task = new OrchestrationTask("task-codex-1", "Implement adapter", WorkspaceId: Guid.NewGuid(), ProjectId: "astra");

        var submission = await adapter.SubmitAsync(task, ["evidence/phase-current"]);
        var events = new List<CodexAdapterEvent>();
        await foreach (var item in adapter.StreamEventsAsync(submission.ExecutionId)) events.Add(item);
        var result = await adapter.CollectResultAsync(submission.ExecutionId);

        Assert.Equal("task-codex-1", runner.Request!.TaskId);
        Assert.NotEqual(Guid.Empty, runner.Request.WorkspaceId);
        Assert.Equal("astra", runner.Request.ProjectId);
        Assert.Equal(["started", "status", "report"], events.Select(x => x.Kind));
        Assert.Equal(["evidence/phase-current/codex-report.md"], result.EvidenceReferences);
        Assert.True(result.RequiresCodexReview);
        Assert.False(result.IsPassed);
    }

    [Fact]
    public async Task Codex_adapter_fails_closed_when_no_local_runner_is_configured()
    {
        var runner = new DeterministicRunner(isConfigured: false);
        var adapter = new CodexAdapter(runner);
        var task = new OrchestrationTask("task-codex-2", "Do not run", WorkspaceId: Guid.NewGuid(), ProjectId: "astra");

        await Assert.ThrowsAsync<CodexRunnerUnavailableException>(() => adapter.SubmitAsync(task, []));
        Assert.Null(runner.Request);
    }

    [Fact]
    public async Task Conversation_open_request_receives_the_trusted_local_browser_fallback_instruction()
    {
        var runner = new DeterministicRunner(isConfigured: true);
        var adapter = new CodexAdapter(runner);
        var task = new OrchestrationTask("task-open", "conversation:conversation-1:codex:mở YouTube", WorkspaceId: Guid.NewGuid(), ProjectId: "astra");

        await adapter.SubmitAsync(task, []);

        Assert.Contains("rundll32.exe url.dll,FileProtocolHandler", runner.Request!.Payload, StringComparison.Ordinal);
        Assert.EndsWith("mở YouTube", runner.Request.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Codex_adapter_rejects_unsafe_evidence_returned_by_the_runner()
    {
        var adapter = new CodexAdapter(new UnsafeEvidenceRunner());

        await Assert.ThrowsAsync<CodexAdapterValidationException>(() => adapter.CollectResultAsync("codex-run-unsafe"));
    }

    [Theory]
    [InlineData("", "payload")]
    [InlineData("task-1", "")]
    public async Task Codex_adapter_rejects_empty_task_identity_or_payload(string taskId, string payload)
    {
        var adapter = new CodexAdapter(new DeterministicRunner(isConfigured: true));
        var task = new OrchestrationTask(taskId, payload, WorkspaceId: Guid.NewGuid(), ProjectId: "astra");

        await Assert.ThrowsAsync<CodexAdapterValidationException>(() => adapter.SubmitAsync(task, []));
    }

    [Fact]
    public void Selector_returns_the_adapter_for_the_requested_agent_kind()
    {
        var codex = new CodexAdapter(new DeterministicRunner(isConfigured: true));
        var selector = new AgentAdapterSelector([new LocalAgyAdapter(new AgyRunnerOptions()), codex]);

        Assert.IsType<LocalAgyAdapter>(selector.Select(AgentKind.Agy));
        Assert.Same(codex, selector.Select(AgentKind.Codex));
    }

    [Fact]
    public void Selector_rejects_duplicate_agent_kind_registration_with_a_clear_error()
    {
        var first = new CodexAdapter(new DeterministicRunner(isConfigured: true));
        var second = new CodexAdapter(new DeterministicRunner(isConfigured: true));

        var exception = Assert.Throws<AgentAdapterRegistrationException>(() => new AgentAdapterSelector([first, second]));
        Assert.Contains("Codex", exception.Message);
    }

    private sealed class DeterministicRunner(bool isConfigured) : ILocalCodexRunner
    {
        public bool IsConfigured { get; } = isConfigured;
        public CodexRunRequest? Request { get; private set; }

        public Task<LocalCodexRun> SubmitAsync(CodexRunRequest request, CancellationToken ct = default)
        {
            Request = request;
            return Task.FromResult(new LocalCodexRun("codex-run-1"));
        }

        public async IAsyncEnumerable<LocalCodexRunnerEvent> StreamEventsAsync(string runId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            yield return new("started", "Runner accepted the scoped task", DateTimeOffset.UnixEpoch);
            await Task.Yield();
            yield return new("internal-progress", "Implementing without shell access", DateTimeOffset.UnixEpoch);
            yield return new("report", "Evidence is ready for Codex review", DateTimeOffset.UnixEpoch);
        }

        public Task<LocalCodexRunResult> CollectResultAsync(string runId, CancellationToken ct = default) =>
            Task.FromResult(new LocalCodexRunResult("completed", "Implementation report", ["evidence/phase-current/codex-report.md"]));
    }

    private sealed class UnsafeEvidenceRunner : ILocalCodexRunner
    {
        public bool IsConfigured => true;
        public Task<LocalCodexRun> SubmitAsync(CodexRunRequest request, CancellationToken ct = default) => Task.FromResult(new LocalCodexRun("unused"));
        public async IAsyncEnumerable<LocalCodexRunnerEvent> StreamEventsAsync(string runId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default) { yield break; }
        public Task<LocalCodexRunResult> CollectResultAsync(string runId, CancellationToken ct = default) => Task.FromResult(new LocalCodexRunResult("completed", "report", ["..\\outside.md"]));
    }
}
