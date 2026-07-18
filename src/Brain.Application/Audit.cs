using Brain.SharedKernel.Ids;

namespace Brain.Application.Audit;
public sealed record AuditEvent(string Action, ClientId ClientId, WorkspaceId WorkspaceId, string? ProjectId = null, string? CorrelationId = null, string? Data = null, DateTimeOffset? OccurredAt = null);
public interface IAuditWriter { Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default); }
