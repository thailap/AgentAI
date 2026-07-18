namespace Brain.Domain.Policies; public sealed record RuleOverride(string Key,string Value,int Version,string Source,RuleLayer Layer=RuleLayer.Global);
