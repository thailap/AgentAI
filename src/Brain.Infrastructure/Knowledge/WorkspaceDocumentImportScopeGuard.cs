using Brain.Application.Knowledge;
using Brain.Application.Projects;
using Brain.SharedKernel.Ids;

namespace Brain.Infrastructure.Knowledge;

/// <summary>Prevents non-HTTP import callers from persisting documents outside a real workspace/project pair.</summary>
public sealed class WorkspaceDocumentImportScopeGuard(IWorkspaceScopeStore scopes) : IDocumentImportScopeGuard
{
    public async Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) =>
        await scopes.GetProjectAsync(workspaceId, projectId, ct) is not null;
}
