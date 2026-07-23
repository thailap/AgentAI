using Brain.Application.Knowledge;
using Brain.SharedKernel.Ids;

namespace Brain.IntegrationTests.Knowledge;

internal sealed class AllowDocumentImportScopeGuard : IDocumentImportScopeGuard
{
    public static AllowDocumentImportScopeGuard Instance { get; } = new();
    public Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) => Task.FromResult(true);
}
