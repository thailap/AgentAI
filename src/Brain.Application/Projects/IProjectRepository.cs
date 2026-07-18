using Brain.Application.Auth; using Brain.Domain.Projects; using Brain.SharedKernel.Ids;
namespace Brain.Application.Projects;
public interface IProjectRepository { Task AddAsync(Project project,CancellationToken ct=default); Task<IReadOnlyList<Project>> ListAsync(WorkspaceId workspaceId, AuthorizationContext auth,CancellationToken ct=default); }
