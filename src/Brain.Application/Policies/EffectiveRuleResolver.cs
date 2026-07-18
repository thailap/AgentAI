using Brain.Domain.Policies; using Brain.SharedKernel.Ids;
namespace Brain.Application.Policies;
public sealed class EffectiveRuleResolver(IEnumerable<RuleOverride> source) : IEffectiveRuleResolver {
 public Task<EffectiveRules> ResolveAsync(WorkspaceId workspaceId,ProjectId projectId,TaskId? taskId,CancellationToken cancellationToken){ var d=new Dictionary<string,RuleOverride>(); foreach(var r in source.OrderBy(x=>x.Layer)) d[r.Key]=r; return Task.FromResult(new EffectiveRules(d)); }
}
