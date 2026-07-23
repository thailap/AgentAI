using Brain.SharedKernel.Ids;

namespace Brain.Application.Knowledge;

public sealed record ResearchReport(
    Guid Id,
    WorkspaceId WorkspaceId,
    ProjectId ProjectId,
    string Query,
    string Summary,
    IReadOnlyList<KnowledgeSearchHit> Citations,
    string Provenance,
    DateTimeOffset CreatedAt);

public interface IResearchReportStore
{
    Task SaveAsync(ResearchReport report, CancellationToken ct = default);
    Task<IReadOnlyList<ResearchReport>> ListAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default);
}
