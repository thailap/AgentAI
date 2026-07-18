using Brain.Application.Knowledge;
using Brain.Infrastructure.Knowledge;
using Xunit;
namespace Brain.IntegrationTests.Knowledge;
public class DocumentImportIsolationTests
{
    [Fact] public async Task Same_checksum_in_different_projects_is_not_deduplicated() { var s = new DocumentImportStore(); var uc = new ImportDocument(s); var a = await uc.ExecuteAsync(new(new(Guid.NewGuid()), new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "x")); var b = await uc.ExecuteAsync(new(a.Value!.WorkspaceId, new(Guid.NewGuid()), "o", "1", "MIT", "i", "text/plain", ".txt", "x")); Assert.NotEqual(a.Value!.ProjectId, b.Value!.ProjectId); Assert.Equal(2, s.Documents.Count); }
}
