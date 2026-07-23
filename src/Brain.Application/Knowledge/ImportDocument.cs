using System.Security.Cryptography;
using System.Text;
using Brain.Application;
using Brain.Domain.Knowledge;
using Brain.SharedKernel.Ids;
using Brain.Application.Audit;

namespace Brain.Application.Knowledge;

public sealed record ImportDocumentRequest(WorkspaceId WorkspaceId, ProjectId ProjectId, string SourceOwner, string Version, string ConsentLicense, string Classification, string ContentType, string Extension, string Content, string? Checksum = null, bool Approved = false, ClientId ClientId = default, string? CorrelationId = null, string? Title = null);
public interface IDocumentImportStore { Task<KnowledgeDocument?> FindAsync(WorkspaceId workspaceId, ProjectId projectId, string checksum, string version, CancellationToken ct = default); Task SaveAsync(KnowledgeDocument document, CancellationToken ct = default); }
public interface IDocumentImportScopeGuard { Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default); }
public sealed class ImportDocument(IDocumentImportStore store, IDocumentImportScopeGuard scopeGuard, DocumentImportPolicy? policy = null, IAuditWriter? audit = null)
{
    private readonly DocumentImportPolicy _policy = policy ?? DocumentImportPolicy.Default;
    public async Task<Result<KnowledgeDocument>> ExecuteAsync(ImportDocumentRequest request, CancellationToken ct = default)
    {
        if (request.WorkspaceId.Value == Guid.Empty || request.ProjectId.Value == Guid.Empty) return Result<KnowledgeDocument>.Failure(new("scope_required", "WorkspaceId and ProjectId are required"));
        if (!await scopeGuard.ExistsAsync(request.WorkspaceId, request.ProjectId, ct)) return Result<KnowledgeDocument>.Failure(new("scope_not_found", "Project was not found in the workspace"));
        if (string.IsNullOrWhiteSpace(request.SourceOwner) || string.IsNullOrWhiteSpace(request.Version) || string.IsNullOrWhiteSpace(request.ConsentLicense)) return Result<KnowledgeDocument>.Failure(new("metadata_required", "Source owner, version and consent/license are required"));
        var bytes = Encoding.UTF8.GetBytes(request.Content ?? string.Empty); var checksum = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(request.Checksum) && !checksum.Equals(request.Checksum, StringComparison.OrdinalIgnoreCase)) return Result<KnowledgeDocument>.Failure(new("checksum_mismatch", "Checksum does not match content"));
        var validation = _policy.Validate(request.ContentType, request.Extension, bytes.LongLength); if (!validation.Allowed) return Result<KnowledgeDocument>.Failure(new(validation.Code!, "Document rejected by allowlist"));
        var existing = await store.FindAsync(request.WorkspaceId, request.ProjectId, checksum, request.Version, ct); if (existing is not null) return Result<KnowledgeDocument>.Success(existing);
        var doc = new KnowledgeDocument(request.ProjectId, request.WorkspaceId, request.SourceOwner.Trim(), request.Version.Trim(), request.Classification.Trim(), request.ContentType, checksum, DocumentImportPolicy.Redact(request.Content ?? string.Empty), !request.Approved, "user-provided", ImportJobState.Ready, Title: request.Title?.Trim());
        await store.SaveAsync(doc, ct);
        if (audit is not null && request.ClientId.Value != Guid.Empty)
            await audit.WriteAsync(new AuditEvent("knowledge.document.imported", request.ClientId, request.WorkspaceId, request.ProjectId.Value.ToString(), request.CorrelationId, $"checksum={checksum};version={request.Version.Trim()};untrusted={!request.Approved}"), ct);
        return Result<KnowledgeDocument>.Success(doc);
    }
}
