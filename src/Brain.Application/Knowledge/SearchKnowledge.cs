using Brain.Domain.Knowledge;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Knowledge;

public sealed record SearchKnowledgeRequest(WorkspaceId WorkspaceId, ProjectId ProjectId, string Query, int Limit = 20);
public sealed record KnowledgeSearchHit(Guid DocumentId, string Snippet, string Citation, string Version, string SourceOwner, string Provenance, double Score);
public interface IKnowledgeSearchStore
{
    Task<IReadOnlyList<KnowledgeSearchHit>> SearchAsync(SearchKnowledgeRequest request, CancellationToken ct = default);
}
public sealed class SearchKnowledge(IKnowledgeSearchStore store)
{
    public async Task<Result<IReadOnlyList<KnowledgeSearchHit>>> ExecuteAsync(SearchKnowledgeRequest request, CancellationToken ct = default)
    {
        if (request.WorkspaceId.Value == Guid.Empty || request.ProjectId.Value == Guid.Empty)
            return Result<IReadOnlyList<KnowledgeSearchHit>>.Failure(new("scope_required", "WorkspaceId and ProjectId are required"));
        if (string.IsNullOrWhiteSpace(request.Query))
            return Result<IReadOnlyList<KnowledgeSearchHit>>.Failure(new("query_required", "Query is required"));
        return Result<IReadOnlyList<KnowledgeSearchHit>>.Success(await store.SearchAsync(request, ct));
    }
}
