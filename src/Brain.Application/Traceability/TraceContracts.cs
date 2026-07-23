namespace Brain.Application.Traceability;

public sealed record TraceEventDraft(
    Guid WorkspaceId,
    Guid ProjectId,
    string TraceId,
    string Kind,
    string Actor,
    string EntityId,
    string EntityType,
    string IdempotencyKey,
    string? FromEventId = null,
    string? Relation = null,
    string? Data = null);

public sealed record TraceEvent(
    string Id,
    Guid WorkspaceId,
    Guid ProjectId,
    string TraceId,
    long Sequence,
    string Kind,
    string Actor,
    string EntityId,
    string EntityType,
    string IdempotencyKey,
    string? FromEventId,
    string? Relation,
    string? Data,
    DateTimeOffset OccurredAt)
{
    public static TraceEvent Create(TraceEventDraft draft, long sequence) => new(
        Guid.NewGuid().ToString("N"), draft.WorkspaceId, draft.ProjectId,
        draft.TraceId.Trim(), sequence, draft.Kind.Trim(), draft.Actor.Trim(),
        draft.EntityId.Trim(), draft.EntityType.Trim(), draft.IdempotencyKey.Trim(),
        draft.FromEventId?.Trim(), draft.Relation?.Trim(), draft.Data,
        DateTimeOffset.UtcNow);
}

public interface ITraceStore
{
    Task<TraceEvent> AppendAsync(TraceEventDraft draft, CancellationToken ct = default);
    Task<IReadOnlyList<TraceEvent>> ListAsync(Guid workspaceId, Guid projectId, string traceId, CancellationToken ct = default);
}
