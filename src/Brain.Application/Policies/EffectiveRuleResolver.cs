using Brain.Domain.Policies; using Brain.SharedKernel.Ids;
namespace Brain.Application.Policies;
public sealed class EffectiveRuleResolver(IEnumerable<RuleOverride> source) : IEffectiveRuleResolver {
 public Task<EffectiveRules> ResolveAsync(WorkspaceId workspaceId,ProjectId projectId,TaskId? taskId,CancellationToken cancellationToken){ var d=new Dictionary<string,RuleOverride>(); foreach(var r in source.OrderBy(x=>x.Layer)){ if(r.Layer==RuleLayer.Global && (r.WorkspaceId is not null || r.ProjectId is not null || r.TaskId is not null)) continue; if(r.Layer==RuleLayer.Workspace && r.WorkspaceId != workspaceId) continue; if(r.Layer==RuleLayer.Project && (r.WorkspaceId != workspaceId || r.ProjectId != projectId)) continue; if(r.Layer==RuleLayer.Task && (taskId is null || r.WorkspaceId != workspaceId || r.ProjectId != projectId || r.TaskId != taskId)) continue; d[r.Key]=r; } return Task.FromResult(new EffectiveRules(d)); }
}
