using Brain.Application.Policies; using Brain.Domain.Policies; using Brain.SharedKernel.Ids; using Xunit;
namespace Brain.UnitTests.Policies;
public sealed class EffectiveRuleResolverTests { [Fact] public async Task Project_overrides_global(){ var g=new RuleOverride("x","g",1,"a"); var p=new RuleOverride("x","p",2,"b"); var r=new EffectiveRuleResolver(new[]{g,p}); var e=await r.ResolveAsync(new WorkspaceId(Guid.NewGuid()),new ProjectId(Guid.NewGuid()),null,default); Assert.Equal("p",e.Values["x"].Value); } }
