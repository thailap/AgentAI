using Brain.SharedKernel.Ids;

namespace Brain.Domain.Knowledge;

public enum ImportJobState { Queued, Processing, Ready, Rejected, Cancelled }
public sealed record KnowledgeDocument(ProjectId ProjectId, WorkspaceId WorkspaceId, string SourceOwner, string Version, string Classification, string ContentType, string Checksum, string Content, bool IsUntrusted, string Provenance, ImportJobState State = ImportJobState.Ready, Guid? PersistedId = null, string? Title = null)
{
    public Guid Id { get; } = PersistedId ?? Guid.NewGuid();
}
