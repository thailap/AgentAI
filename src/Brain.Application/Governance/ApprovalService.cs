using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Brain.Application.Governance;

public enum ApprovalActionType
{
    Permission = 1,
    Skill = 2,
    Mcp = 3,
    Dependency = 4,
    Code = 5,
    Deploy = 6,
}

public enum ApprovalStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3,
    Expired = 4,
    Revoked = 5,
}

public sealed record CreateApprovalRequest(
    Guid WorkspaceId,
    string ProjectId,
    string? TraceId,
    string? CorrelationId,
    ApprovalActionType ActionType,
    string ActionHash,
    string Target,
    string Actor,
    string? Reason,
    string? RollbackReference,
    string IdempotencyKey);

public sealed record DecideApprovalRequest(
    string ApprovalRequestId,
    Guid WorkspaceId,
    string ProjectId,
    ApprovalStatus Status,
    string ActionHash,
    string Actor,
    string Reason,
    string? RollbackReference,
    string IdempotencyKey);

public sealed record ApprovalRequestDraft(
    Guid WorkspaceId,
    string ProjectId,
    string? TraceId,
    string? CorrelationId,
    ApprovalActionType ActionType,
    string ActionHash,
    string Target,
    string Actor,
    string? Reason,
    string? RollbackReference,
    string IdempotencyKey,
    DateTimeOffset RequestedAt);

public sealed record ApprovalDecisionDraft(
    string ApprovalRequestId,
    Guid WorkspaceId,
    string ProjectId,
    ApprovalStatus Status,
    string ActionHash,
    string Actor,
    string Reason,
    string? RollbackReference,
    string IdempotencyKey,
    DateTimeOffset DecidedAt);

public sealed record ApprovalDecision(
    string Id,
    string ApprovalRequestId,
    Guid WorkspaceId,
    string ProjectId,
    ApprovalStatus Status,
    string ActionHash,
    string Actor,
    string Reason,
    string? RollbackReference,
    string IdempotencyKey,
    DateTimeOffset DecidedAt)
{
    public static ApprovalDecision Create(ApprovalDecisionDraft draft) => new(
        Guid.NewGuid().ToString("N"), draft.ApprovalRequestId.Trim(), draft.WorkspaceId,
        draft.ProjectId.Trim(), draft.Status, ApprovalActionHash.Normalize(draft.ActionHash),
        draft.Actor.Trim(), draft.Reason.Trim(), draft.RollbackReference?.Trim(),
        draft.IdempotencyKey.Trim(), draft.DecidedAt);
}

public sealed record ApprovalRequest(
    string Id,
    Guid WorkspaceId,
    string ProjectId,
    string? TraceId,
    string? CorrelationId,
    ApprovalActionType ActionType,
    string ActionHash,
    string Target,
    ApprovalStatus Status,
    string Actor,
    string? Reason,
    string? RollbackReference,
    string IdempotencyKey,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ApprovalDecision> Decisions)
{
    public static ApprovalRequest Create(ApprovalRequestDraft draft) => new(
        Guid.NewGuid().ToString("N"), draft.WorkspaceId, draft.ProjectId.Trim(),
        draft.TraceId?.Trim(), draft.CorrelationId?.Trim(), draft.ActionType,
        ApprovalActionHash.Normalize(draft.ActionHash), draft.Target.Trim(), ApprovalStatus.Pending,
        draft.Actor.Trim(), draft.Reason?.Trim(), draft.RollbackReference?.Trim(),
        draft.IdempotencyKey.Trim(), draft.RequestedAt, draft.RequestedAt, []);
}

public sealed record ApprovalDecisionResult(ApprovalRequest Request, ApprovalDecision Decision);

public interface IApprovalStore
{
    Task InitializeAsync(CancellationToken ct = default);
    Task<ApprovalRequest> CreateAsync(ApprovalRequestDraft draft, CancellationToken ct = default);
    Task<ApprovalRequest?> GetAsync(Guid workspaceId, string projectId, string id, CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalRequest>> ListAsync(Guid workspaceId, string projectId, ApprovalStatus? status = null, CancellationToken ct = default);
    Task<ApprovalDecisionResult> DecideAsync(ApprovalDecisionDraft draft, CancellationToken ct = default);
    Task<IReadOnlyList<ApprovalDecision>> ListDecisionsAsync(Guid workspaceId, string projectId, string approvalRequestId, CancellationToken ct = default);
}

public static partial class ApprovalActionHash
{
    [GeneratedRegex("^[a-fA-F0-9]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex Sha256Pattern();

    public static bool IsValid(string? value) => !string.IsNullOrWhiteSpace(value) && Sha256Pattern().IsMatch(value.Trim());
    public static string Normalize(string value) => value.Trim().ToLowerInvariant();

    public static string Compute(Guid workspaceId, string projectId, ApprovalActionType actionType, string target)
    {
        var canonical = $"v1|{workspaceId:D}|{projectId.Trim()}|{actionType.ToString().ToLowerInvariant()}|{target.Trim()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant();
    }
}

public sealed class ApprovalService(IApprovalStore store)
{
    public async Task<Result<ApprovalRequest>> CreateAsync(CreateApprovalRequest request, CancellationToken ct = default)
    {
        if (request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId))
            return Result<ApprovalRequest>.Failure(new("approval_scope_required", "WorkspaceId and ProjectId are required."));
        if (!ApprovalActionHash.IsValid(request.ActionHash))
            return Result<ApprovalRequest>.Failure(new("approval_action_hash_required", "A SHA-256 action hash is required."));
        if (!Enum.IsDefined(request.ActionType) || string.IsNullOrWhiteSpace(request.Target) || string.IsNullOrWhiteSpace(request.Actor)
            || string.IsNullOrWhiteSpace(request.IdempotencyKey)
            || string.IsNullOrWhiteSpace(request.TraceId) && string.IsNullOrWhiteSpace(request.CorrelationId))
            return Result<ApprovalRequest>.Failure(new("approval_request_invalid", "Action type, target, actor, correlation and idempotency key are required."));

        var canonicalHash = ApprovalActionHash.Compute(request.WorkspaceId, request.ProjectId, request.ActionType, request.Target);
        if (!string.Equals(ApprovalActionHash.Normalize(request.ActionHash), canonicalHash, StringComparison.Ordinal))
            return Result<ApprovalRequest>.Failure(new("approval_action_hash_mismatch", "The client action hash does not match the canonical scoped action."));

        var draft = new ApprovalRequestDraft(
            request.WorkspaceId, request.ProjectId.Trim(), request.TraceId, request.CorrelationId,
            request.ActionType, canonicalHash, request.Target,
            request.Actor, request.Reason, request.RollbackReference, request.IdempotencyKey,
            DateTimeOffset.UtcNow);
        var created = await store.CreateAsync(draft, ct);
        if (!SameRequestPayload(created, draft))
            return Result<ApprovalRequest>.Failure(new("approval_idempotency_conflict", "The idempotency key is already bound to another action."));
        return Result<ApprovalRequest>.Success(created);
    }

    public async Task<Result<ApprovalRequest>> DecideAsync(DecideApprovalRequest request, CancellationToken ct = default)
    {
        if (request.WorkspaceId == Guid.Empty || string.IsNullOrWhiteSpace(request.ProjectId) || string.IsNullOrWhiteSpace(request.ApprovalRequestId))
            return Result<ApprovalRequest>.Failure(new("approval_scope_required", "Approval id, WorkspaceId and ProjectId are required."));
        if (!ApprovalActionHash.IsValid(request.ActionHash))
            return Result<ApprovalRequest>.Failure(new("approval_action_hash_required", "A SHA-256 action hash is required."));
        if (request.Status is ApprovalStatus.Pending || !Enum.IsDefined(request.Status)
            || string.IsNullOrWhiteSpace(request.Actor) || string.IsNullOrWhiteSpace(request.Reason)
            || string.IsNullOrWhiteSpace(request.IdempotencyKey))
            return Result<ApprovalRequest>.Failure(new("approval_decision_invalid", "Decision status, actor, reason and idempotency key are required."));

        var current = await store.GetAsync(request.WorkspaceId, request.ProjectId.Trim(), request.ApprovalRequestId.Trim(), ct);
        if (current is null)
            return Result<ApprovalRequest>.Failure(new("approval_not_found", "Approval request was not found in the selected scope."));
        var normalizedHash = ApprovalActionHash.Normalize(request.ActionHash);
        if (!string.Equals(current.ActionHash, normalizedHash, StringComparison.Ordinal))
            return Result<ApprovalRequest>.Failure(new("approval_action_hash_mismatch", "The decision does not match the approved action hash."));

        var existingDecision = (await store.ListDecisionsAsync(request.WorkspaceId, request.ProjectId.Trim(), current.Id, ct))
            .SingleOrDefault(x => x.IdempotencyKey == request.IdempotencyKey.Trim());
        if (existingDecision is not null)
        {
            if (SameDecisionPayload(existingDecision, request, normalizedHash))
                return Result<ApprovalRequest>.Success(current);
            return Result<ApprovalRequest>.Failure(new("approval_idempotency_conflict", "The idempotency key is already bound to another decision."));
        }

        if (!CanTransition(current.Status, request.Status))
            return Result<ApprovalRequest>.Failure(new("approval_invalid_transition", $"Cannot transition approval from {current.Status} to {request.Status}."));

        try
        {
            var result = await store.DecideAsync(new(
                current.Id, request.WorkspaceId, request.ProjectId.Trim(), request.Status, normalizedHash,
                request.Actor, request.Reason, request.RollbackReference, request.IdempotencyKey,
                DateTimeOffset.UtcNow), ct);
            if (!SameDecisionPayload(result.Decision, request, normalizedHash))
                return Result<ApprovalRequest>.Failure(new("approval_idempotency_conflict", "The idempotency key is already bound to another decision."));
            return Result<ApprovalRequest>.Success(result.Request);
        }
        catch (InvalidOperationException exception)
        {
            return Result<ApprovalRequest>.Failure(new("approval_invalid_transition", exception.Message));
        }
    }

    public async Task<Result<ApprovalRequest>> GetAsync(Guid workspaceId, string projectId, string id, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(id))
            return Result<ApprovalRequest>.Failure(new("approval_scope_required", "Approval id, WorkspaceId and ProjectId are required."));
        var request = await store.GetAsync(workspaceId, projectId.Trim(), id.Trim(), ct);
        if (request is null)
            return Result<ApprovalRequest>.Failure(new("approval_not_found", "Approval request was not found in the selected scope."));
        var decisions = await store.ListDecisionsAsync(workspaceId, projectId.Trim(), id.Trim(), ct);
        return Result<ApprovalRequest>.Success(request with { Decisions = decisions });
    }

    public async Task<IReadOnlyList<ApprovalRequest>> ListAsync(Guid workspaceId, string projectId, ApprovalStatus? status = null, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId))
            throw new ArgumentException("WorkspaceId and ProjectId are required.");
        var normalizedProject = projectId.Trim();
        var requests = await store.ListAsync(workspaceId, normalizedProject, status, ct);
        var hydrated = new List<ApprovalRequest>(requests.Count);
        foreach (var request in requests)
        {
            var decisions = await store.ListDecisionsAsync(workspaceId, normalizedProject, request.Id, ct);
            hydrated.Add(request with { Decisions = decisions });
        }
        return hydrated;
    }

    public async Task<bool> IsApprovedAsync(Guid workspaceId, string projectId, ApprovalActionType actionType, string target, string actionHash, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId) || !Enum.IsDefined(actionType)
            || string.IsNullOrWhiteSpace(target) || !ApprovalActionHash.IsValid(actionHash))
            return false;
        var canonicalHash = ApprovalActionHash.Compute(workspaceId, projectId, actionType, target);
        if (!string.Equals(canonicalHash, ApprovalActionHash.Normalize(actionHash), StringComparison.Ordinal))
            return false;
        var approvals = await store.ListAsync(workspaceId, projectId.Trim(), ApprovalStatus.Approved, ct);
        return approvals.Any(x => x.ActionType == actionType
            && string.Equals(x.Target, target.Trim(), StringComparison.Ordinal)
            && string.Equals(x.ActionHash, canonicalHash, StringComparison.Ordinal));
    }

    private static bool SameRequestPayload(ApprovalRequest existing, ApprovalRequestDraft draft) =>
        existing.ActionType == draft.ActionType
        && string.Equals(existing.ActionHash, draft.ActionHash, StringComparison.Ordinal)
        && string.Equals(existing.Target, draft.Target.Trim(), StringComparison.Ordinal)
        && string.Equals(existing.Actor, draft.Actor.Trim(), StringComparison.Ordinal)
        && string.Equals(NormalizeOptional(existing.TraceId), NormalizeOptional(draft.TraceId), StringComparison.Ordinal)
        && string.Equals(NormalizeOptional(existing.CorrelationId), NormalizeOptional(draft.CorrelationId), StringComparison.Ordinal)
        && string.Equals(NormalizeOptional(existing.Reason), NormalizeOptional(draft.Reason), StringComparison.Ordinal)
        && string.Equals(NormalizeOptional(existing.RollbackReference), NormalizeOptional(draft.RollbackReference), StringComparison.Ordinal);

    private static bool SameDecisionPayload(ApprovalDecision existing, DecideApprovalRequest request, string normalizedHash) =>
        existing.Status == request.Status
        && string.Equals(existing.ActionHash, normalizedHash, StringComparison.Ordinal)
        && string.Equals(existing.Actor, request.Actor.Trim(), StringComparison.Ordinal)
        && string.Equals(existing.Reason, request.Reason.Trim(), StringComparison.Ordinal)
        && string.Equals(NormalizeOptional(existing.RollbackReference), NormalizeOptional(request.RollbackReference), StringComparison.Ordinal);

    private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static bool CanTransition(ApprovalStatus current, ApprovalStatus next) =>
        current == ApprovalStatus.Pending && next is ApprovalStatus.Approved or ApprovalStatus.Rejected or ApprovalStatus.Expired
        || current == ApprovalStatus.Approved && next == ApprovalStatus.Revoked;
}
