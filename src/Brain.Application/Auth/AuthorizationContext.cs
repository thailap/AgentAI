using Brain.SharedKernel.Ids;
namespace Brain.Application.Auth;
public sealed record AuthorizationContext(ClientId ClientId,WorkspaceId WorkspaceId,IReadOnlySet<ProjectId> Projects,IReadOnlySet<string> Capabilities);
public sealed record GrantDecision(bool Allowed,string Reason){public static GrantDecision Allow()=>new(true,"allowed");}
