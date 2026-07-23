namespace Brain.Application.Interviews;

public sealed record AstraInterviewOption(string Value, string Label, string Description);
public sealed record AstraInterviewQuestion(string Id, string Prompt, string Reason, bool Required, IReadOnlyList<AstraInterviewOption> Options);
public sealed record AstraInterviewSession(
    Guid Id,
    Guid WorkspaceId,
    string ProjectId,
    string Topic,
    string State,
    AstraInterviewQuestion Question,
    string? Answer,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public interface IAstraInterviewStore
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<AstraInterviewSession> EnsureNanobotAsync(Guid workspaceId, string projectId, CancellationToken cancellationToken = default);
    Task<AstraInterviewSession?> GetActiveAsync(Guid workspaceId, string projectId, CancellationToken cancellationToken = default);
    Task<AstraInterviewSession?> AnswerAsync(Guid id, Guid workspaceId, string projectId, string answer, CancellationToken cancellationToken = default);
}

public static class AstraInterviewPolicy
{
    private static readonly IReadOnlyList<AstraInterviewOption> NanobotOptions =
    [
        new("capability", "Năng lực", "Ưu tiên học hỏi các khả năng nổi bật của Nanobot."),
        new("integration", "Tích hợp", "Ưu tiên kiến trúc, API và khả năng tích hợp."),
        new("security", "An toàn", "Ưu tiên bảo mật, governance và kiểm soát rủi ro."),
        new("all", "Đánh giá toàn diện", "So sánh đầy đủ rồi xếp hạng nâng cấp."),
    ];

    public static AstraInterviewSession StartNanobotInterview(Guid workspaceId, string projectId, DateTimeOffset now) =>
        workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectId)
            ? throw new ArgumentException("Workspace and project scope are required.")
            : new(Guid.NewGuid(), workspaceId, projectId.Trim(), "nanobot-upgrade", "waiting_user",
                new("nanobot-upgrade-priority", "Bạn muốn Astra ưu tiên đánh giá khía cạnh nào của Nanobot?",
                    "Câu trả lời sẽ quyết định trọng số của báo cáo so sánh và Upgrade Plan.", true, NanobotOptions),
                null, now, now);

    public static AstraInterviewSession Answer(AstraInterviewSession session, string answer, DateTimeOffset now)
    {
        var normalized = answer?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized) || !session.Question.Options.Any(option => option.Value == normalized))
            throw new ArgumentException("Answer must match one of the available options.", nameof(answer));
        return session with { State = "completed", Answer = normalized, UpdatedAt = now };
    }
}
