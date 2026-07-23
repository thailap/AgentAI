namespace Brain.Application.Orchestration;

public sealed record PlannedTask(
    string Id,
    string Title,
    string Payload,
    IReadOnlyList<string>? DependsOn = null)
{
    public IReadOnlyList<string> Dependencies => DependsOn ?? [];
}

public sealed record OrchestrationPlan(string Id, string Goal, IReadOnlyList<PlannedTask> Tasks);

public interface ITaskPlanner
{
    Task<OrchestrationPlan> CreatePlanAsync(string goal, CancellationToken ct = default);
}

public static class OrchestrationPlanValidator
{
    public const int MaxTaskPayloadCharacters = 4000;

    public static Result<OrchestrationPlan> Validate(OrchestrationPlan plan)
    {
        if (string.IsNullOrWhiteSpace(plan.Id) || string.IsNullOrWhiteSpace(plan.Goal) || plan.Tasks.Count == 0)
            return Result<OrchestrationPlan>.Failure(new("orchestration_plan_invalid", "A plan requires an id, goal, and at least one task."));

        var tasks = new Dictionary<string, PlannedTask>(StringComparer.Ordinal);
        foreach (var task in plan.Tasks)
        {
            if (string.IsNullOrWhiteSpace(task.Id) || !tasks.TryAdd(task.Id, task))
                return Result<OrchestrationPlan>.Failure(new("orchestration_plan_duplicate_task", "Task ids must be non-empty and unique."));
            if (task.Payload.Length > MaxTaskPayloadCharacters)
                return Result<OrchestrationPlan>.Failure(new("orchestration_plan_task_too_large", $"Task '{task.Id}' exceeds {MaxTaskPayloadCharacters} characters; split it into smaller dependent tasks."));
        }

        foreach (var task in plan.Tasks)
            foreach (var dependency in task.Dependencies)
                if (!tasks.ContainsKey(dependency))
                    return Result<OrchestrationPlan>.Failure(new("orchestration_plan_unknown_dependency", $"Task '{task.Id}' depends on unknown task '{dependency}'."));

        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in plan.Tasks)
            if (HasCycle(task.Id, tasks, visiting, visited))
                return Result<OrchestrationPlan>.Failure(new("orchestration_plan_cycle", "Task dependencies must form a directed acyclic graph."));

        return Result<OrchestrationPlan>.Success(plan);
    }

    private static bool HasCycle(string id, IReadOnlyDictionary<string, PlannedTask> tasks, ISet<string> visiting, ISet<string> visited)
    {
        if (visited.Contains(id)) return false;
        if (!visiting.Add(id)) return true;

        foreach (var dependency in tasks[id].Dependencies)
            if (HasCycle(dependency, tasks, visiting, visited)) return true;

        visiting.Remove(id);
        visited.Add(id);
        return false;
    }
}

public sealed record QaFinding(string Code, string Message, string Severity);

public enum QaReviewAuthority { AgentSelfAssessment, Codex }

public sealed record QaReview
{
    public QaReview(string taskId, string reviewer, QaReviewAuthority authority, int score, string summary, IReadOnlyList<QaFinding> findings)
    {
        if (score is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(score), "QA score must be between 0 and 100.");
        if (string.IsNullOrWhiteSpace(taskId)) throw new ArgumentException("Task id is required.", nameof(taskId));
        if (string.IsNullOrWhiteSpace(reviewer)) throw new ArgumentException("Reviewer is required.", nameof(reviewer));
        TaskId = taskId;
        Reviewer = reviewer;
        Authority = authority;
        Score = score;
        Summary = summary;
        Findings = findings;
    }

    public string TaskId { get; }
    public string Reviewer { get; }
    public QaReviewAuthority Authority { get; }
    public int Score { get; }
    public string Summary { get; }
    public IReadOnlyList<QaFinding> Findings { get; }
    public bool IsAccepted => Authority == QaReviewAuthority.Codex && Score >= QaRetryPolicy.MinimumPassingScore;
}

public interface IQaReviewer
{
    Task<QaReview> ReviewAsync(PlannedTask task, TaskExecutionResult execution, CancellationToken ct = default);
}

public enum QaRetryAction { Pass, Retry, Block }

public sealed record QaRetryDecision(QaRetryAction Action, string Reason);

public static class QaRetryPolicy
{
    public const int MinimumPassingScore = 90;

    public static QaRetryDecision Decide(QaReview review, int attempts, int maxAttempts)
    {
        if (attempts < 0) throw new ArgumentOutOfRangeException(nameof(attempts));
        if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        if (review.Authority != QaReviewAuthority.Codex)
            return new(QaRetryAction.Block, "Only an authoritative Codex review can decide task pass or retry.");
        if (review.IsAccepted) return new(QaRetryAction.Pass, $"QA score {review.Score} meets the minimum score of {MinimumPassingScore}.");
        return attempts < maxAttempts
            ? new(QaRetryAction.Retry, $"QA score {review.Score} is below {MinimumPassingScore}; retry budget remains.")
            : new(QaRetryAction.Block, $"QA score {review.Score} is below {MinimumPassingScore}; retry budget is exhausted.");
    }
}

public sealed record TaskExecutionMetrics(DateTimeOffset StartedAt, DateTimeOffset CompletedAt, TimeSpan Elapsed, int Attempts)
{
    public static TaskExecutionMetrics From(DateTimeOffset startedAt, DateTimeOffset completedAt, int attempts)
    {
        if (completedAt < startedAt) throw new ArgumentOutOfRangeException(nameof(completedAt));
        if (attempts < 1) throw new ArgumentOutOfRangeException(nameof(attempts));
        return new(startedAt, completedAt, completedAt - startedAt, attempts);
    }
}

public sealed record TaskExecutionResult(
    string ExecutionId,
    string TaskId,
    string Summary,
    IReadOnlyList<string> ArtifactReferences,
    TaskExecutionMetrics? Metrics = null);

public interface IAgentTaskExecutor
{
    string AgentId { get; }
    Task<TaskExecutionResult> ExecuteAsync(PlannedTask task, CancellationToken ct = default);
}
