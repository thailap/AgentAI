using Brain.Application.Auth; using Brain.SharedKernel.Ids;
namespace Brain.Infrastructure.Auth;
public sealed class ClientGrantService : IClientGrantService
{
 public GrantDecision Authorize(AuthorizationContext c,WorkspaceId w,ProjectId p,string cap)=>Authorize(c,w,p,cap,new(false,null));
 public GrantDecision Authorize(AuthorizationContext c,WorkspaceId w,ProjectId p,string cap,ClientGrant g)=>g.Revoked?new(false,"revoked"):g.ExpiresAt<DateTimeOffset.UtcNow?new(false,"expired"):c.WorkspaceId!=w?new(false,"workspace_denied"):!c.Projects.Contains(p)?new(false,"project_denied"):!c.Capabilities.Contains(cap)?new(false,"capability_denied"):GrantDecision.Allow();
}
