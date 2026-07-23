using Brain.Application.Orchestration;
using System.Text.Json;

namespace Brain.Infrastructure.Orchestration;

public sealed class DurableOrchestrationTask
{
    public string Id { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public TaskState State { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public string? WorkerId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ProjectId { get; set; } = string.Empty;
    public string? Report { get; set; }
    public string? EvidenceReferencesJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public OrchestrationTask ToContract() => new(Id, Payload, State, Attempts, LeaseUntil, WorkerId, WorkspaceId, ProjectId, Report, string.IsNullOrWhiteSpace(EvidenceReferencesJson) ? [] : JsonSerializer.Deserialize<string[]>(EvidenceReferencesJson) ?? [], CreatedAt);
    public static DurableOrchestrationTask From(OrchestrationTask task) => new()
    {
        Id = task.Id,
        Payload = task.Payload,
        State = task.State,
        Attempts = task.Attempts,
        LeaseUntil = task.LeaseUntil,
        WorkerId = task.WorkerId,
        WorkspaceId = task.WorkspaceId,
        ProjectId = task.ProjectId ?? string.Empty,
        Report = task.Report,
        EvidenceReferencesJson = JsonSerializer.Serialize(task.EvidenceReferences ?? []),
        CreatedAt = task.CreatedAt ?? DateTimeOffset.UtcNow
    };
}
