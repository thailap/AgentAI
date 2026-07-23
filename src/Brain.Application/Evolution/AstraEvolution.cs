namespace Brain.Application.Evolution;

public sealed record AstraEvolutionProfile(
    int Level,
    int Xp,
    string Stage,
    string ActiveSkill,
    string Pet,
    string ActiveItem,
    DateTimeOffset UpdatedAt)
{
    public static AstraEvolutionProfile CreateDefault() =>
        new(1, 0, "Core Chamber", "core", "Nova", "Core Halo", DateTimeOffset.UtcNow);
}

public sealed record AstraEvolutionEvent(
    string IdempotencyKey,
    string Skill,
    int Xp,
    string EvidenceReference,
    Guid WorkspaceId,
    string ProjectId,
    DateTimeOffset OccurredAt);

public sealed record ResearchSignal(
    string Source,
    string Url,
    string Title,
    double Relevance,
    double Confidence,
    double Growth,
    bool Official,
    DateTimeOffset ObservedAt);

public sealed record EvolutionItem(
    string Id,
    string Name,
    string Skill,
    string Rarity,
    double MarketScore,
    string Status,
    string SourceUrl,
    string Reason,
    DateTimeOffset CreatedAt);

public enum ResearchSessionState { queued, researching, completed, failed }
public sealed record ResearchSession(
    Guid Id, Guid WorkspaceId, string ProjectId, string TraceId,
    IReadOnlyList<string> Keywords, ResearchSessionState State,
    int SignalCount, string? Conclusion, string? Error,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid? RetryOf);

public interface IAstraEvolutionStore
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<AstraEvolutionProfile> GetAsync(CancellationToken cancellationToken = default);
    Task<AstraEvolutionProfile> ApplyEventAsync(AstraEvolutionEvent evolutionEvent, CancellationToken cancellationToken = default);
    Task<EvolutionItem?> SaveResearchAsync(IReadOnlyCollection<ResearchSignal> signals, CancellationToken cancellationToken = default);
    Task<ResearchSession> CreateResearchSessionAsync(Guid workspaceId, string projectId, string traceId, IReadOnlyCollection<string> keywords, Guid? retryOf = null, CancellationToken cancellationToken = default);
    Task<ResearchSession?> UpdateResearchSessionAsync(Guid id, ResearchSessionState state, int signalCount, string? conclusion = null, string? error = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ResearchSession>> ListResearchSessionsAsync(Guid workspaceId, string projectId, CancellationToken cancellationToken = default);
}

public interface IAstraMarketResearch
{
    Task<IReadOnlyList<ResearchSignal>> ResearchAsync(IReadOnlyCollection<string> keywords, CancellationToken cancellationToken = default);
}

public static class AstraEvolutionPolicy
{
    private static readonly HashSet<string> Skills = ["core", "voice", "code", "browser", "image", "knowledge", "review"];

    public static AstraEvolutionProfile Apply(AstraEvolutionProfile profile, AstraEvolutionEvent evolutionEvent)
    {
        if (string.IsNullOrWhiteSpace(evolutionEvent.EvidenceReference))
            throw new ArgumentException("Evidence reference is required.", nameof(evolutionEvent));
        if (string.IsNullOrWhiteSpace(evolutionEvent.IdempotencyKey))
            throw new ArgumentException("Idempotency key is required.", nameof(evolutionEvent));

        var skill = Skills.Contains(evolutionEvent.Skill) ? evolutionEvent.Skill : "core";
        var level = Math.Max(profile.Level, 1);
        var xp = profile.Xp + Math.Clamp(evolutionEvent.Xp, 0, 500);
        while (xp >= level * 100)
        {
            xp -= level * 100;
            level++;
        }

        return profile with
        {
            Level = level,
            Xp = xp,
            Stage = StageFor(level),
            ActiveSkill = skill,
            Pet = PetFor(skill),
            UpdatedAt = evolutionEvent.OccurredAt,
        };
    }

    public static string StageFor(int level) => level switch
    {
        >= 20 => "Cosmic Command",
        >= 10 => "Quantum Lab",
        >= 5 => "Neural Grid",
        _ => "Core Chamber",
    };

    public static string PetFor(string skill) => skill switch
    {
        "code" => "Byte",
        "browser" or "knowledge" => "Scout",
        "review" => "Sentry",
        "voice" => "Pulse",
        "image" => "Prism",
        _ => "Nova",
    };
}
