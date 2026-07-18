using Brain.Application.Knowledge;
using Brain.Domain.Knowledge;
using Brain.SharedKernel.Ids;

namespace Brain.Infrastructure.Knowledge;
public sealed class DocumentImportStore : IDocumentImportStore
{
    private readonly List<KnowledgeDocument> _documents = new();
    public Task<KnowledgeDocument?> FindAsync(ProjectId projectId, string checksum, string version, CancellationToken ct = default) => Task.FromResult(_documents.FirstOrDefault(x => x.ProjectId == projectId && x.Checksum == checksum && x.Version == version));
    public Task SaveAsync(KnowledgeDocument document, CancellationToken ct = default) { _documents.Add(document); return Task.CompletedTask; }
    public IReadOnlyList<KnowledgeDocument> Documents => _documents;
}
