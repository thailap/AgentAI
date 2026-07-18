using Brain.Application.Auth;
using Brain.Application.Projects;
using Brain.SharedKernel.Ids;

namespace Brain.Mcp.Tools;

public sealed class ProjectTools(ListProjects listProjects, GetProjectContext getContext)
{
    public Task<Brain.Application.Result<IReadOnlyList<Brain.Domain.Projects.Project>>> ListAsync(AuthorizationContext auth, CancellationToken ct = default) => listProjects.ExecuteAsync(auth, ct);
    public Task<Brain.Application.Result<Brain.Domain.Projects.Project>> GetContextAsync(ProjectId projectId, AuthorizationContext auth, CancellationToken ct = default) => getContext.ExecuteAsync(projectId, auth, ct);
}
