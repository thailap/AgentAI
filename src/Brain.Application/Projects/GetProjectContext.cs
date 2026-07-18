using Brain.Application.Auth;
using Brain.Domain.Projects;
using Brain.SharedKernel.Ids;

namespace Brain.Application.Projects;
public sealed class GetProjectContext(IProjectRepository repository)
{
    public async Task<Result<Project>> ExecuteAsync(ProjectId projectId, AuthorizationContext authorization, CancellationToken ct = default)
    {
        var projects = await repository.ListAsync(authorization.WorkspaceId, authorization, ct);
        var project = projects.FirstOrDefault(p => p.Id == projectId);
        return project is null ? Result<Project>.Failure(new("not_found", "Project was not found")) : Result<Project>.Success(project);
    }
}
