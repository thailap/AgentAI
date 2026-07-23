using Brain.Application.Evolution;
using Xunit;

namespace Brain.UnitTests.Evolution;

public sealed class AstraMarketResearchTests
{
    [Fact]
    public void Official_high_quality_signal_forges_safe_item()
    {
        var item = AstraMarketItemForge.CreateItem([
            new ResearchSignal("github-release", "https://github.com/vuejs/core/releases", "Vue performance", .92, .95, .84, true, DateTimeOffset.UtcNow)
        ]);

        Assert.NotNull(item);
        Assert.Equal("equipped", item.Status);
        Assert.Equal("browser", item.Skill);
        Assert.True(item.MarketScore >= .8);
    }

    [Fact]
    public void Weak_single_unofficial_signal_is_not_forged()
    {
        var item = AstraMarketItemForge.CreateItem([
            new ResearchSignal("blog", "https://example.test/post", "Unknown tool", .5, .4, .2, false, DateTimeOffset.UtcNow)
        ]);

        Assert.Null(item);
    }

    [Fact]
    public void Two_independent_sources_can_forge_an_item()
    {
        var now = DateTimeOffset.UtcNow;
        var item = AstraMarketItemForge.CreateItem([
            new ResearchSignal("github", "https://github.com/org/tool", "Repository agent", .9, .82, .8, false, now),
            new ResearchSignal("advisory", "https://advisory.example/tool", "Repository agent", .86, .88, .7, false, now)
        ]);

        Assert.NotNull(item);
    }
}
