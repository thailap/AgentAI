using Brain.SharedKernel.Ids;

namespace Brain.Domain.Datasets;

/// A safe, reviewable training sample. Raw chain-of-thought and secrets must never be stored.
public sealed record DatasetSample(
    WorkspaceId WorkspaceId,
    ProjectId ProjectId,
    string Input,
    string Output,
    string Version,
    string Source,
    string License,
    bool ConsentGranted,
    bool Redacted,
    decimal EvaluationScore,
    string ReviewStatus = "Codex-PASS")
{
    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; } = DateTimeOffset.UtcNow;
}
