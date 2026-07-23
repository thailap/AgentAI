using Brain.Application.Knowledge;
using Brain.Infrastructure.Knowledge;
using Brain.SharedKernel.Ids;
using Brain.Application.Audit;
using Xunit;

namespace Brain.UnitTests.Knowledge;
public class DocumentImportPolicyTests
{
    [Fact] public async Task Requires_scope_and_allowlist() { var uc = new ImportDocument(new DocumentImportStore(), AllowScope.Instance); var r = await uc.ExecuteAsync(new(new(), new(), "owner", "1", "MIT", "internal", "text/plain", ".txt", "ok")); Assert.Equal("scope_required", r.Error!.Code); }
    [Fact] public async Task Redacts_secrets_and_marks_untrusted() { var uc = new ImportDocument(new DocumentImportStore(), AllowScope.Instance); var r = await uc.ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "owner", "1", "MIT", "internal", "text/plain", ".txt", "api_key=abc123")); Assert.True(r.IsSuccess); Assert.Contains("[REDACTED]", r.Value!.Content); Assert.True(r.Value.IsUntrusted); }
    [Fact] public async Task Checksum_is_idempotent_by_project_and_version() { var s = new DocumentImportStore(); var uc = new ImportDocument(s, AllowScope.Instance); var q = new ImportDocumentRequest(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "same"); var a = await uc.ExecuteAsync(q); var b = await uc.ExecuteAsync(q); Assert.Equal(a.Value!.Id, b.Value!.Id); Assert.Single(s.Documents); }
    [Fact] public async Task Rejects_unsupported_type() { var r = await new ImportDocument(new DocumentImportStore(), AllowScope.Instance).ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "image/png", ".png", "x")); Assert.Equal("content_type_not_allowed", r.Error!.Code); }
    [Fact] public async Task Rejects_non_textual_default_policy_type() { var r = await new ImportDocument(new DocumentImportStore(), AllowScope.Instance).ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "application/json", ".json", "{}")); Assert.Equal("content_type_not_allowed", r.Error!.Code); }
    [Fact] public async Task Rejects_orphan_scope_before_writing() { var store = new DocumentImportStore(); var request = new ImportDocumentRequest(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "safe"); var result = await new ImportDocument(store, RejectScope.Instance).ExecuteAsync(request); Assert.Equal("scope_not_found", result.Error!.Code); Assert.Empty(store.Documents); }
    [Fact] public async Task Writes_audit_for_scoped_import() { var audit = new TestAuditWriter(); var client = new ClientId(Guid.NewGuid()); var request = new ImportDocumentRequest(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "safe", ClientId: client, CorrelationId: "corr-1"); var result = await new ImportDocument(new DocumentImportStore(), AllowScope.Instance, audit: audit).ExecuteAsync(request); Assert.True(result.IsSuccess); Assert.Single(audit.Events); Assert.Equal("knowledge.document.imported", audit.Events[0].Action); }
    private sealed class TestAuditWriter : IAuditWriter { public List<AuditEvent> Events { get; } = new(); public Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default) { Events.Add(auditEvent); return Task.CompletedTask; } }
    private sealed class AllowScope : IDocumentImportScopeGuard { public static AllowScope Instance { get; } = new(); public Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) => Task.FromResult(true); }
    private sealed class RejectScope : IDocumentImportScopeGuard { public static RejectScope Instance { get; } = new(); public Task<bool> ExistsAsync(WorkspaceId workspaceId, ProjectId projectId, CancellationToken ct = default) => Task.FromResult(false); }
}
