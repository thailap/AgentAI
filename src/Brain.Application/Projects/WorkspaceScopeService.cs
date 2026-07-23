using Brain.Domain.Projects;
using Brain.Domain.Workspaces;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Projects;

/// <summary>
/// Read model boundary for public workspace/project navigation. A project is
/// always resolved through its owning workspace; callers cannot use a project
/// identifier from another workspace as a valid scope.
/// </summary>
public interface IWorkspaceScopeStore
{
    Task<IReadOnlyList<Workspace>> ListWorkspacesAsync(CancellationToken ct = default);
    Task<Workspace?> GetWorkspaceAsync(WorkspaceId workspaceId, CancellationToken ct = default);
    Task<IReadOnlyList<Project>> ListProjectsAsync(WorkspaceId workspaceId, CancellationToken ct = default);
    Task<Project?> GetProjectAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default);
}

public sealed class WorkspaceScopeService(IWorkspaceScopeStore store)
{
    public Task<IReadOnlyList<Workspace>> ListWorkspacesAsync(CancellationToken ct = default) => store.ListWorkspacesAsync(ct);

    public async Task<Result<Workspace>> EnsureWorkspaceAsync(WorkspaceId workspaceId, CancellationToken ct = default)
    {
        if (workspaceId.Value == Guid.Empty)
            return Result<Workspace>.Failure(new("workspace_required", "WorkspaceId is required"));

        var workspace = await store.GetWorkspaceAsync(workspaceId, ct);
        return workspace is null
            ? Result<Workspace>.Failure(new("workspace_not_found", "Workspace was not found"))
            : Result<Workspace>.Success(workspace);
    }

    public async Task<Result<IReadOnlyList<Project>>> ListProjectsAsync(WorkspaceId workspaceId, CancellationToken ct = default)
    {
        var workspace = await EnsureWorkspaceAsync(workspaceId, ct);
        if (!workspace.IsSuccess)
            return Result<IReadOnlyList<Project>>.Failure(workspace.Error!);

        return Result<IReadOnlyList<Project>>.Success(await store.ListProjectsAsync(workspaceId, ct));
    }

    public async Task<Result<Project>> EnsureProjectScopeAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default)
    {
        if (workspaceId.Value == Guid.Empty || projectId.Value == Guid.Empty)
            return Result<Project>.Failure(new("scope_required", "WorkspaceId and ProjectId are required"));

        var project = await store.GetProjectAsync(workspaceId, projectId, ct);
        return project is null
            ? Result<Project>.Failure(new("scope_not_found", "Project was not found in the workspace"))
            : Result<Project>.Success(project);
    }
}
