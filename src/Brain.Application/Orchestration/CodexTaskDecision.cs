using Brain.Application.Audit;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Orchestration;

public enum TaskDecision { Approve, Reject }

public sealed record CodexTaskDecisionRequest(
    string TaskId,
    TaskDecision Decision,
    ClientId CodexClientId,
    WorkspaceId WorkspaceId,
    string ProjectId,
    string CorrelationId,
    string? Reason = null);

public sealed record CodexTaskDecisionResult(string TaskId, TaskState State, string CorrelationId);

public interface ICodexTaskDecisionService
{
    Task<Result<CodexTaskDecisionResult>> DecideAsync(CodexTaskDecisionRequest request, CancellationToken ct = default);
}

public sealed class CodexTaskDecisionService(ITaskQueue queue, IAuditWriter audit) : ICodexTaskDecisionService
{
    public const int MaxFixAttempts = 3;

    public async Task<Result<CodexTaskDecisionResult>> DecideAsync(CodexTaskDecisionRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TaskId) || string.IsNullOrWhiteSpace(request.ProjectId) || string.IsNullOrWhiteSpace(request.CorrelationId)
            || request.CodexClientId.Value == Guid.Empty || request.WorkspaceId.Value == Guid.Empty)
            return Result<CodexTaskDecisionResult>.Failure(new("codex_decision_invalid_scope", "Task, workspace, project, Codex client, and correlation id are required."));

        var task = (await queue.SnapshotAsync(ct)).FirstOrDefault(x => x.Id == request.TaskId);
        if (task is null) return Result<CodexTaskDecisionResult>.Failure(new("task_not_found", "Task was not found."));
        if (task.WorkspaceId != request.WorkspaceId.Value || !string.Equals(task.ProjectId, request.ProjectId, StringComparison.Ordinal))
            return Result<CodexTaskDecisionResult>.Failure(new("task_scope_mismatch", "Task does not belong to the requested workspace and project."));
        if (task.State != TaskState.waiting_codex || string.IsNullOrWhiteSpace(task.WorkerId))
            return Result<CodexTaskDecisionResult>.Failure(new("task_not_waiting_codex", "Only a leased task waiting for Codex can be decided."));

        var nextState = request.Decision == TaskDecision.Approve
            ? TaskState.passed
            : task.Attempts < MaxFixAttempts ? TaskState.fixing : TaskState.blocked;
        if (request.Decision == TaskDecision.Reject)
            await queue.SetResultAsync(task.Id, task.WorkerId, $"codex-rejected={request.Reason?.Trim() ?? "No feedback provided."}", [], ct);
        await queue.SetStateAsync(task.Id, task.WorkerId, nextState, ct);
        var persisted = (await queue.SnapshotAsync(ct)).FirstOrDefault(x => x.Id == task.Id);
        if (persisted?.State != nextState)
            return Result<CodexTaskDecisionResult>.Failure(new("codex_decision_conflict", "Task transition was not persisted; no approval audit was written."));
        await audit.WriteAsync(new AuditEvent(
            request.Decision == TaskDecision.Approve ? "orchestration.task.approved" : "orchestration.task.rejected",
            request.CodexClientId,
            request.WorkspaceId,
            request.ProjectId,
            request.CorrelationId,
            $"taskId={task.Id};reason={request.Reason?.Trim() ?? string.Empty}"), ct);
        return Result<CodexTaskDecisionResult>.Success(new(task.Id, nextState, request.CorrelationId));
    }
}
