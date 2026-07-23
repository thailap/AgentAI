using Brain.Application.Orchestration;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public sealed class PlannerQaPolicyTests
{
    [Fact]
    public void Plan_rejects_an_oversized_task_that_should_be_split()
    {
        var plan = new OrchestrationPlan("p", "goal", [new PlannedTask("code", "Code", new string('x', OrchestrationPlanValidator.MaxTaskPayloadCharacters + 1))]);
        var result = OrchestrationPlanValidator.Validate(plan);
        Assert.False(result.IsSuccess);
        Assert.Equal("orchestration_plan_task_too_large", result.Error?.Code);
    }
    [Fact]
    public void Validate_accepts_a_dependency_dag()
    {
        var plan = new OrchestrationPlan(
            "plan-1",
            "Build Astra",
            [
                new PlannedTask("design", "Design", "Create design"),
                new PlannedTask("implement", "Implement", "Implement feature", ["design"]),
                new PlannedTask("review", "Review", "Review feature", ["implement"])
            ]);

        Assert.True(OrchestrationPlanValidator.Validate(plan).IsSuccess);
    }

    [Fact]
    public void Validate_rejects_a_cycle()
    {
        var plan = new OrchestrationPlan(
            "plan-1",
            "Build Astra",
            [
                new PlannedTask("a", "A", "A", ["b"]),
                new PlannedTask("b", "B", "B", ["a"])
            ]);

        var result = OrchestrationPlanValidator.Validate(plan);

        Assert.False(result.IsSuccess);
        Assert.Equal("orchestration_plan_cycle", result.Error?.Code);
    }

    [Fact]
    public void Validate_rejects_unknown_dependency()
    {
        var plan = new OrchestrationPlan("plan-1", "Build Astra", [new PlannedTask("implement", "Implement", "Implement", ["missing"])]);

        var result = OrchestrationPlanValidator.Validate(plan);

        Assert.False(result.IsSuccess);
        Assert.Equal("orchestration_plan_unknown_dependency", result.Error?.Code);
    }

    [Theory]
    [InlineData(90, 1, 3, QaRetryAction.Pass)]
    [InlineData(89, 1, 3, QaRetryAction.Retry)]
    [InlineData(89, 3, 3, QaRetryAction.Block)]
    public void Qa_retry_policy_requires_Codex_score_of_90_and_remaining_attempts(int score, int attempts, int maxAttempts, QaRetryAction expected)
    {
        var review = new QaReview("task-1", "codex", QaReviewAuthority.Codex, score, "summary", []);

        var decision = QaRetryPolicy.Decide(review, attempts, maxAttempts);

        Assert.Equal(expected, decision.Action);
    }

    [Fact]
    public void Qa_review_rejects_score_outside_0_to_100()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new QaReview("task-1", "codex", QaReviewAuthority.Codex, 101, "summary", []));
    }

    [Fact]
    public void Agent_self_score_of_100_cannot_pass_a_task()
    {
        var review = new QaReview("task-1", "agy", QaReviewAuthority.AgentSelfAssessment, 100, "self score", []);

        var decision = QaRetryPolicy.Decide(review, attempts: 1, maxAttempts: 3);

        Assert.Equal(QaRetryAction.Block, decision.Action);
    }

    [Fact]
    public void Qa_retry_policy_rejects_negative_attempt_count()
    {
        var review = new QaReview("task-1", "codex", QaReviewAuthority.Codex, 89, "summary", []);

        Assert.Throws<ArgumentOutOfRangeException>(() => QaRetryPolicy.Decide(review, attempts: -1, maxAttempts: 3));
    }

    [Fact]
    public void Execution_metrics_calculates_elapsed_time_and_preserves_attempt_count()
    {
        var startedAt = DateTimeOffset.Parse("2026-07-18T08:00:00+00:00");
        var completedAt = startedAt.AddSeconds(12);

        var metrics = TaskExecutionMetrics.From(startedAt, completedAt, attempts: 2);

        Assert.Equal(TimeSpan.FromSeconds(12), metrics.Elapsed);
        Assert.Equal(2, metrics.Attempts);
    }
}
