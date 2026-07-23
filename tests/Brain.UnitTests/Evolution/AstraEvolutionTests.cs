using Brain.Application.Evolution;
using Xunit;

namespace Brain.UnitTests.Evolution;

public sealed class AstraEvolutionTests
{
    [Fact]
    public void Evidence_event_advances_the_single_global_profile()
    {
        var profile = AstraEvolutionProfile.CreateDefault();
        var result = AstraEvolutionPolicy.Apply(profile, new AstraEvolutionEvent(
            "task-001", "code", 120, "evidence://codex/pass", Guid.NewGuid(), "project-a", DateTimeOffset.UtcNow));

        Assert.Equal(2, result.Level);
        Assert.Equal(20, result.Xp);
        Assert.Equal("code", result.ActiveSkill);
        Assert.Equal("Byte", result.Pet);
        Assert.Equal("Core Chamber", result.Stage);
    }

    [Fact]
    public void Event_without_evidence_is_rejected()
    {
        var profile = AstraEvolutionProfile.CreateDefault();

        Assert.Throws<ArgumentException>(() => AstraEvolutionPolicy.Apply(profile,
            new AstraEvolutionEvent("task-002", "review", 50, "", Guid.NewGuid(), "project-a", DateTimeOffset.UtcNow)));
    }

    [Theory]
    [InlineData(5, "Neural Grid")]
    [InlineData(10, "Quantum Lab")]
    [InlineData(20, "Cosmic Command")]
    public void Level_selects_evolution_stage(int level, string stage) =>
        Assert.Equal(stage, AstraEvolutionPolicy.StageFor(level));

    [Theory]
    [InlineData("browser", "Scout")]
    [InlineData("knowledge", "Scout")]
    [InlineData("review", "Sentry")]
    [InlineData("voice", "Pulse")]
    public void Skill_selects_pet(string skill, string pet) =>
        Assert.Equal(pet, AstraEvolutionPolicy.PetFor(skill));
}
