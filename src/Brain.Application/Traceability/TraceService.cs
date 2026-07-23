namespace Brain.Application.Traceability;

public sealed class TraceService(ITraceStore store)
{
    public Task<TraceEvent> AppendAsync(TraceEventDraft draft, CancellationToken ct = default)
    {
        ValidateScope(draft.WorkspaceId, draft.ProjectId, draft.TraceId);
        if (string.IsNullOrWhiteSpace(draft.Kind) || string.IsNullOrWhiteSpace(draft.Actor)
            || string.IsNullOrWhiteSpace(draft.EntityId) || string.IsNullOrWhiteSpace(draft.EntityType)
            || string.IsNullOrWhiteSpace(draft.IdempotencyKey))
            throw new ArgumentException("Trace kind, actor, entity and idempotency key are required.", nameof(draft));
        return store.AppendAsync(draft, ct);
    }

    public Task<IReadOnlyList<TraceEvent>> GetAsync(Guid workspaceId, Guid projectId, string traceId, CancellationToken ct = default)
    {
        ValidateScope(workspaceId, projectId, traceId);
        return store.ListAsync(workspaceId, projectId, traceId.Trim(), ct);
    }

    private static void ValidateScope(Guid workspaceId, Guid projectId, string traceId)
    {
        if (workspaceId == Guid.Empty || projectId == Guid.Empty || string.IsNullOrWhiteSpace(traceId))
            throw new ArgumentException("WorkspaceId, ProjectId and TraceId are required.");
    }
}
