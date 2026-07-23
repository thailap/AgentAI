using Brain.SharedKernel.Ids;

namespace Brain.Application.Knowledge;

public sealed record KnowledgeDocumentSummary(
    Guid Id,
    string Title,
    string SourceOwner,
    string Version,
    string Classification,
    string ContentType,
    bool IsUntrusted,
    string Provenance);

public sealed record KnowledgeDocumentDetail(
    Guid Id,
    string Title,
    string SourceOwner,
    string Version,
    string Classification,
    string ContentType,
    bool IsUntrusted,
    string Provenance,
    string Content);

public interface IKnowledgeDocumentReader
{
    Task<IReadOnlyList<KnowledgeDocumentSummary>> ListAsync(WorkspaceId workspaceId, ProjectId projectId, string? query, int limit, CancellationToken ct = default);
    Task<KnowledgeDocumentDetail?> GetAsync(WorkspaceId workspaceId, ProjectId projectId, Guid documentId, CancellationToken ct = default);
}

public sealed class ListKnowledgeDocuments(IKnowledgeDocumentReader store)
{
    public async Task<Result<IReadOnlyList<KnowledgeDocumentSummary>>> ExecuteAsync(WorkspaceId workspaceId, ProjectId projectId, string? query, int limit, CancellationToken ct = default)
    {
        if (workspaceId.Value == Guid.Empty || projectId.Value == Guid.Empty)
            return Result<IReadOnlyList<KnowledgeDocumentSummary>>.Failure(new("scope_required", "WorkspaceId and ProjectId are required"));

        return Result<IReadOnlyList<KnowledgeDocumentSummary>>.Success(
            await store.ListAsync(workspaceId, projectId, string.IsNullOrWhiteSpace(query) ? null : query.Trim(), Math.Clamp(limit, 1, 100), ct));
    }
}

public sealed class GetKnowledgeDocument(IKnowledgeDocumentReader store)
{
    public async Task<Result<KnowledgeDocumentDetail>> ExecuteAsync(WorkspaceId workspaceId, ProjectId projectId, Guid documentId, CancellationToken ct = default)
    {
        if (workspaceId.Value == Guid.Empty || projectId.Value == Guid.Empty || documentId == Guid.Empty)
            return Result<KnowledgeDocumentDetail>.Failure(new("scope_required", "WorkspaceId, ProjectId and document id are required"));

        var document = await store.GetAsync(workspaceId, projectId, documentId, ct);
        return document is null
            ? Result<KnowledgeDocumentDetail>.Failure(new("not_found", "Document was not found in the selected scope"))
            : Result<KnowledgeDocumentDetail>.Success(document);
    }
}
