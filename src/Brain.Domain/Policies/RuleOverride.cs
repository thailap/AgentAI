using Brain.SharedKernel.Ids;
namespace Brain.Domain.Policies;
public sealed record RuleOverride(string Key,string Value,int Version,string Source,RuleLayer Layer=RuleLayer.Global,WorkspaceId? WorkspaceId=null,ProjectId? ProjectId=null,TaskId? TaskId=null);
