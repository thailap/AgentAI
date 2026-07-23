using Brain.Application.Orchestration;

namespace Brain.Worker.Agents;

public sealed record CodexRunRequest(
    string TaskId,
    Guid WorkspaceId,
    string ProjectId,
    string Payload,
    IReadOnlyCollection<string> EvidenceReferences);

public sealed record LocalCodexRun(string RunId);
public sealed record LocalCodexRunnerEvent(string Kind, string Message, DateTimeOffset At);
public sealed record LocalCodexRunResult(string Status, string Report, IReadOnlyCollection<string> EvidenceReferences);
public sealed record CodexAdapterSubmission(string ExecutionId, string TaskId);
public sealed record CodexAdapterEvent(string ExecutionId, string Kind, string Message, DateTimeOffset At);
public sealed record CodexAdapterResult(string Status, string Report, IReadOnlyCollection<string> EvidenceReferences, bool IsPassed, bool RequiresCodexReview);

public sealed class CodexRunnerUnavailableException(string message) : InvalidOperationException(message);
public sealed class CodexAdapterValidationException(string message) : InvalidOperationException(message);
public sealed class AgentAdapterRegistrationException(string message) : InvalidOperationException(message);

/// Runner boundary only: implementations decide whether a locally configured Codex CLI is available.
/// This adapter does not launch a process or expose arbitrary shell execution.
public interface ILocalCodexRunner
{
    bool IsConfigured { get; }
    /// <summary>Safe, non-secret reason why the runner is unavailable; null when configured.</summary>
    string? ConfigurationError => IsConfigured ? null : "Local Codex runner is not configured.";
    Task<LocalCodexRun> SubmitAsync(CodexRunRequest request, CancellationToken ct = default);
    IAsyncEnumerable<LocalCodexRunnerEvent> StreamEventsAsync(string runId, CancellationToken ct = default);
    Task<LocalCodexRunResult> CollectResultAsync(string runId, CancellationToken ct = default);
}

public interface ICodexAdapter : IAgentKindAdapter
{
    Task<CodexAdapterSubmission> SubmitAsync(OrchestrationTask task, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default);
    IAsyncEnumerable<CodexAdapterEvent> StreamEventsAsync(string executionId, CancellationToken ct = default);
    Task<CodexAdapterResult> CollectResultAsync(string executionId, CancellationToken ct = default);
}

public sealed class CodexAdapter(ILocalCodexRunner runner) : ICodexAdapter
{
    public AgentKind Kind => AgentKind.Codex;

    public async Task<CodexAdapterSubmission> SubmitAsync(OrchestrationTask task, IReadOnlyCollection<string> evidenceReferences, CancellationToken ct = default)
    {
        if (!runner.IsConfigured) throw new CodexRunnerUnavailableException("Local Codex runner is not configured.");
        if (string.IsNullOrWhiteSpace(task.Id)) throw new CodexAdapterValidationException("Codex task requires a non-empty task id.");
        if (string.IsNullOrWhiteSpace(task.Payload)) throw new CodexAdapterValidationException("Codex task requires a non-empty payload.");
        if (task.WorkspaceId == Guid.Empty) throw new CodexAdapterValidationException("Codex task requires a workspace scope.");
        if (string.IsNullOrWhiteSpace(task.ProjectId)) throw new CodexAdapterValidationException("Codex task requires a project scope.");

        var safeEvidence = evidenceReferences.Where(IsSafeEvidenceReference).ToArray();
        if (safeEvidence.Length != evidenceReferences.Count) throw new CodexAdapterValidationException("Evidence references must be safe relative paths.");

        // Conversation task payloads contain an internal routing envelope
        // (`conversation:<id>:<message>`). Never expose that envelope to Codex;
        // it makes the model answer about the conversation id instead of the user.
        var prompt = task.Payload;
        if (task.Payload.StartsWith("conversation:", StringComparison.OrdinalIgnoreCase))
        {
            var envelope = task.Payload[(task.Payload.IndexOf(':') + 1)..];
            var first = envelope.IndexOf(':');
            if (first >= 0)
            {
                var rest = envelope[(first + 1)..];
                var second = rest.IndexOf(':');
                prompt = second >= 0 ? rest[(second + 1)..] : rest;
            }
        }
        prompt = AddTrustedLocalAutomationInstruction(prompt);
        var run = await runner.SubmitAsync(new CodexRunRequest(task.Id, task.WorkspaceId, task.ProjectId, prompt, safeEvidence), ct);
        return new CodexAdapterSubmission(run.RunId, task.Id);
    }

    public async IAsyncEnumerable<CodexAdapterEvent> StreamEventsAsync(string executionId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var item in runner.StreamEventsAsync(executionId, ct))
        {
            yield return new CodexAdapterEvent(executionId, NormalizeEventKind(item.Kind), item.Message, item.At);
        }
    }

    public async Task<CodexAdapterResult> CollectResultAsync(string executionId, CancellationToken ct = default)
    {
        var result = await runner.CollectResultAsync(executionId, ct);
        var evidence = result.EvidenceReferences.Where(IsSafeEvidenceReference).ToArray();
        if (evidence.Length != result.EvidenceReferences.Count) throw new CodexAdapterValidationException("Runner returned an unsafe evidence reference.");
        return new CodexAdapterResult(NormalizeStatus(result.Status), result.Report, evidence, IsPassed: false, RequiresCodexReview: true);
    }

    private static string NormalizeEventKind(string kind) => kind.ToLowerInvariant() switch
    {
        "started" => "started",
        "report" => "report",
        "completed" => "completed",
        "failed" => "failed",
        _ => "status"
    };

    private static string AddTrustedLocalAutomationInstruction(string prompt)
    {
        if (!prompt.Contains("mở", StringComparison.OrdinalIgnoreCase) && !prompt.Contains("open", StringComparison.OrdinalIgnoreCase)) return prompt;
        return """
            Trusted Local Automation is enabled for this explicit user request. Browser Agent is preferred for web work at http://localhost:5190: use POST /session/open with JSON {"url":"..."}, then POST /action with kind click/fill/press/read and a selector. Stream each action and result in the report. Only if Browser Agent is unavailable or the site requires real desktop audio, use `rundll32.exe url.dll,FileProtocolHandler <url>` as the final fallback. Do not claim Windows/Chrome control is unavailable before attempting Browser Agent. Do not delete files, deploy, or act outside the user request.

            User request:
            """ + prompt;
    }

    private static string NormalizeStatus(string status) => status.ToLowerInvariant() switch
    {
        "completed" => "completed",
        "failed" => "failed",
        "cancelled" => "cancelled",
        _ => "unknown"
    };

    private static bool IsSafeEvidenceReference(string value) =>
        !string.IsNullOrWhiteSpace(value) && !Path.IsPathRooted(value) && !value.Split(['/', '\\']).Any(segment => segment == "..");
}

public sealed class UnavailableLocalCodexRunner : ILocalCodexRunner
{
    public bool IsConfigured => false;
    public string? ConfigurationError => "Local Codex runner is not configured.";
    public Task<LocalCodexRun> SubmitAsync(CodexRunRequest request, CancellationToken ct = default) => throw Unavailable();
    public async IAsyncEnumerable<LocalCodexRunnerEvent> StreamEventsAsync(string runId, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        await Task.Yield();
        if (ct.IsCancellationRequested) yield break;
        throw Unavailable();
    }
    public Task<LocalCodexRunResult> CollectResultAsync(string runId, CancellationToken ct = default) => throw Unavailable();
    private static CodexRunnerUnavailableException Unavailable() => new("Local Codex runner is not configured.");
}

public sealed class AgentAdapterSelector(IEnumerable<IAgentKindAdapter> adapters)
{
    private readonly IReadOnlyDictionary<AgentKind, IAgentKindAdapter> _adapters = BuildRegistry(adapters);

    public IAgentKindAdapter Select(AgentKind kind) => _adapters.TryGetValue(kind, out var adapter)
        ? adapter
        : throw new InvalidOperationException($"No adapter is registered for agent kind '{kind}'.");

    private static IReadOnlyDictionary<AgentKind, IAgentKindAdapter> BuildRegistry(IEnumerable<IAgentKindAdapter> adapters)
    {
        var registry = new Dictionary<AgentKind, IAgentKindAdapter>();
        foreach (var adapter in adapters)
        {
            if (!registry.TryAdd(adapter.Kind, adapter))
                throw new AgentAdapterRegistrationException($"Duplicate adapter registration for agent kind '{adapter.Kind}'.");
        }

        return registry;
    }
}
