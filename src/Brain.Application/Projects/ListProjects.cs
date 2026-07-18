using Brain.Application.Auth;
using Brain.Domain.Projects;

namespace Brain.Application.Projects;
public sealed class ListProjects(IProjectRepository repository)
{
    public async Task<Result<IReadOnlyList<Project>>> ExecuteAsync(AuthorizationContext authorization, CancellationToken ct = default)
    {
        try { return Result<IReadOnlyList<Project>>.Success(await repository.ListAsync(authorization.WorkspaceId, authorization, ct)); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) { return Result<IReadOnlyList<Project>>.Failure(new("internal_error", ex.Message)); }
    }
}
