using Brain.Application.Knowledge;
using Brain.Domain.Knowledge;
using Brain.SharedKernel.Ids;

namespace Brain.Infrastructure.Knowledge;
public sealed class DocumentImportStore : IDocumentImportStore, IKnowledgeSearchStore
{
    private readonly List<KnowledgeDocument> _documents = new();
    public Task<KnowledgeDocument?> FindAsync(WorkspaceId workspaceId, ProjectId projectId, string checksum, string version, CancellationToken ct = default) => Task.FromResult(_documents.FirstOrDefault(x => x.WorkspaceId == workspaceId && x.ProjectId == projectId && x.Checksum == checksum && x.Version == version));
    public Task SaveAsync(KnowledgeDocument document, CancellationToken ct = default) { _documents.Add(document); return Task.CompletedTask; }
    public IReadOnlyList<KnowledgeDocument> Documents => _documents;
    public Task<IReadOnlyList<KnowledgeSearchHit>> SearchAsync(SearchKnowledgeRequest request, CancellationToken ct = default)
    {
        var terms = request.Query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hits = _documents.Where(d => d.WorkspaceId == request.WorkspaceId && d.ProjectId == request.ProjectId && d.State == ImportJobState.Ready)
            .Select(d => (d, score: terms.Count(t => d.Content.Contains(t, StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.score > 0).OrderByDescending(x => x.score).Take(Math.Clamp(request.Limit, 1, 100))
            .Select(x => new KnowledgeSearchHit(x.d.Id, x.d.Content[..Math.Min(240, x.d.Content.Length)], $"{x.d.SourceOwner} · {x.d.Version} · {x.d.Checksum[..Math.Min(12, x.d.Checksum.Length)]}", x.d.Version, x.d.SourceOwner, x.d.Provenance, x.score)).ToList();
        return Task.FromResult<IReadOnlyList<KnowledgeSearchHit>>(hits);
    }
}
