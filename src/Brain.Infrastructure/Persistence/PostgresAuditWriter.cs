using Brain.Application.Audit;
using Brain.SharedKernel.Ids;
using Microsoft.EntityFrameworkCore;

namespace Brain.Infrastructure.Persistence;
public sealed class AuditRecord
{
    public long Id { get; set; }
    public string Action { get; set; } = "";
    public Guid ClientId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string? ProjectId { get; set; }
    public string? CorrelationId { get; set; }
    public string? Data { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
public sealed class PostgresAuditWriter(BrainDbContext db) : IAuditWriter
{
    public async Task WriteAsync(AuditEvent e, CancellationToken ct = default)
    {
        db.AuditRecords.Add(new AuditRecord { Action=e.Action, ClientId=e.ClientId.Value, WorkspaceId=e.WorkspaceId.Value, ProjectId=e.ProjectId, CorrelationId=e.CorrelationId, Data=e.Data, OccurredAt=e.OccurredAt ?? DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
    }
}
