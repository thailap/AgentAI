using Brain.SharedKernel.Ids;
namespace Brain.Application.Auth; public interface IClientGrantService { GrantDecision Authorize(AuthorizationContext context,WorkspaceId workspaceId,ProjectId projectId,string capability); }
