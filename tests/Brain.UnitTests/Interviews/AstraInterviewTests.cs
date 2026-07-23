using Brain.Application.Interviews;
using Xunit;

namespace Brain.UnitTests.Interviews;

public sealed class AstraInterviewTests
{
    [Fact]
    public void Nanobot_interview_starts_with_one_required_priority_question()
    {
        var session = AstraInterviewPolicy.StartNanobotInterview(Guid.NewGuid(), "astra-global", DateTimeOffset.UtcNow);

        Assert.Equal("waiting_user", session.State);
        Assert.True(session.Question.Required);
        Assert.Equal("nanobot-upgrade-priority", session.Question.Id);
        Assert.Contains(session.Question.Options, option => option.Value == "all");
    }

    [Fact]
    public void Valid_answer_completes_the_single_question_interview()
    {
        var session = AstraInterviewPolicy.StartNanobotInterview(Guid.NewGuid(), "astra-global", DateTimeOffset.UtcNow);

        var answered = AstraInterviewPolicy.Answer(session, "security", DateTimeOffset.UtcNow);

        Assert.Equal("completed", answered.State);
        Assert.Equal("security", answered.Answer);
    }

    [Fact]
    public void Unknown_answer_is_rejected()
    {
        var session = AstraInterviewPolicy.StartNanobotInterview(Guid.NewGuid(), "astra-global", DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => AstraInterviewPolicy.Answer(session, "unknown", DateTimeOffset.UtcNow));
    }
}
