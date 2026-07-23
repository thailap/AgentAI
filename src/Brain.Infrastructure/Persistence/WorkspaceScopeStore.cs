using Brain.Application.Projects;
using Brain.Domain.Projects;
using Brain.Domain.Workspaces;
using Brain.SharedKernel.Ids;
using Microsoft.EntityFrameworkCore;

namespace Brain.Infrastructure.Persistence;

public sealed class WorkspaceScopeStore(BrainDbContext db) : IWorkspaceScopeStore
{
    public async Task<IReadOnlyList<Workspace>> ListWorkspacesAsync(CancellationToken ct = default) =>
        await db.Workspaces.AsNoTracking().OrderBy(workspace => workspace.Name).ToListAsync(ct);

    public Task<Workspace?> GetWorkspaceAsync(WorkspaceId workspaceId, CancellationToken ct = default) =>
        db.Workspaces.AsNoTracking().SingleOrDefaultAsync(workspace => workspace.Id == workspaceId, ct);

    public async Task<IReadOnlyList<Project>> ListProjectsAsync(WorkspaceId workspaceId, CancellationToken ct = default) =>
        await db.Projects.AsNoTracking()
            .Where(project => project.WorkspaceId == workspaceId)
            .OrderBy(project => project.Name)
            .ToListAsync(ct);

    public Task<Project?> GetProjectAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) =>
        db.Projects.AsNoTracking().SingleOrDefaultAsync(project => project.WorkspaceId == workspaceId && project.Id == projectId, ct);
}
