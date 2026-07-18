using Brain.SharedKernel.Ids;
namespace Brain.Application.Policies; public interface IEffectiveRuleResolver { Task<EffectiveRules> ResolveAsync(WorkspaceId workspaceId,ProjectId projectId,TaskId? taskId,CancellationToken cancellationToken); }
public sealed record EffectiveRules(IReadOnlyDictionary<string,Brain.Domain.Policies.RuleOverride> Values);
