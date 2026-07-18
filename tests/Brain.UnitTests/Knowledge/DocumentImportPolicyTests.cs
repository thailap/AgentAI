using Brain.Application.Knowledge;
using Brain.Infrastructure.Knowledge;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Knowledge;
public class DocumentImportPolicyTests
{
    [Fact] public async Task Requires_scope_and_allowlist() { var uc = new ImportDocument(new DocumentImportStore()); var r = await uc.ExecuteAsync(new(new(), new(), "owner", "1", "MIT", "internal", "text/plain", ".txt", "ok")); Assert.Equal("scope_required", r.Error!.Code); }
    [Fact] public async Task Redacts_secrets_and_marks_untrusted() { var uc = new ImportDocument(new DocumentImportStore()); var r = await uc.ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "owner", "1", "MIT", "internal", "text/plain", ".txt", "api_key=abc123")); Assert.True(r.IsSuccess); Assert.Contains("[REDACTED]", r.Value!.Content); Assert.True(r.Value.IsUntrusted); }
    [Fact] public async Task Checksum_is_idempotent_by_project_and_version() { var s = new DocumentImportStore(); var uc = new ImportDocument(s); var q = new ImportDocumentRequest(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "same"); var a = await uc.ExecuteAsync(q); var b = await uc.ExecuteAsync(q); Assert.Equal(a.Value!.Id, b.Value!.Id); Assert.Single(s.Documents); }
    [Fact] public async Task Rejects_unsupported_type() { var r = await new ImportDocument(new DocumentImportStore()).ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "image/png", ".png", "x")); Assert.Equal("content_type_not_allowed", r.Error!.Code); }
}
