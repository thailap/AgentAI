using Brain.Application.Audit;
using Brain.Application.Orchestration;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Policies;

public sealed record PermissionRecoveryDecision(
    string TaskId,
    string Permission,
    TaskState TargetState,
    bool AutoRecovered,
    string Reason);

public interface IPermissionRecoveryPolicy
{
    Task<PermissionRecoveryDecision> EvaluateAndRecoverAsync(
        OrchestrationTask task,
        string requestedPermission,
        ClientId clientId,
        string correlationId,
        CancellationToken ct = default);
}

public sealed class PermissionRecoveryPolicy(ITaskQueue queue, IAuditWriter audit) : IPermissionRecoveryPolicy
{
    public async Task<PermissionRecoveryDecision> EvaluateAndRecoverAsync(
        OrchestrationTask task,
        string requestedPermission,
        ClientId clientId,
        string correlationId,
        CancellationToken ct = default)
    {
        var perm = PermissionManifest.IsValidPermission(requestedPermission)
            ? requestedPermission.Trim().ToLowerInvariant()
            : PermissionManifest.PermissionUnsandboxed;

        var isAlreadyApproved = PermissionManifest.IsApproved(task.Payload, perm);

        if (isAlreadyApproved)
        {
            await queue.SetStateAsync(task.Id, task.WorkerId ?? "system", TaskState.queued, ct);
            await audit.WriteAsync(new AuditEvent(
                "orchestration.permission.recovered",
                clientId,
                new WorkspaceId(task.WorkspaceId),
                task.ProjectId ?? "default",
                correlationId,
                $"taskId={task.Id};permission={perm};autoRecovered=true"), ct);

            return new PermissionRecoveryDecision(task.Id, perm, TaskState.queued, true, "Permission already approved in manifest.");
        }

        await queue.SetStateAsync(task.Id, task.WorkerId ?? "system", TaskState.blocked, ct);
        await audit.WriteAsync(new AuditEvent(
            "orchestration.permission.requested",
            clientId,
            new WorkspaceId(task.WorkspaceId),
            task.ProjectId ?? "default",
            correlationId,
            $"taskId={task.Id};permission={perm};autoRecovered=false"), ct);

        return new PermissionRecoveryDecision(task.Id, perm, TaskState.blocked, false, "Permission approval gate required.");
    }
}
