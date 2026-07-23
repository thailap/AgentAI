using Brain.Application.Knowledge;
using Brain.Domain.Knowledge;
using Brain.Infrastructure.Knowledge;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Knowledge;

public sealed class SearchKnowledgeTests
{
    [Fact]
    public async Task Searches_content_with_workspace_and_project_scope_and_returns_trace()
    {
        var workspace = new WorkspaceId(Guid.NewGuid());
        var project = new ProjectId(Guid.NewGuid());
        var store = new DocumentImportStore();
        await store.SaveAsync(new KnowledgeDocument(project, workspace, "owner", "v2", "internal", "text/plain", "abc", "PostgreSQL indexing guide", false, "user-provided"));
        await store.SaveAsync(new KnowledgeDocument(new ProjectId(Guid.NewGuid()), workspace, "other", "v1", "internal", "text/plain", "def", "PostgreSQL indexing guide", false, "user-provided"));

        var result = await new SearchKnowledge(store).ExecuteAsync(new SearchKnowledgeRequest(workspace, project, "postgres indexing"));

        Assert.True(result.IsSuccess);
        var hit = Assert.Single(result.Value!);
        Assert.Equal("v2", hit.Version);
        Assert.Equal("owner", hit.SourceOwner);
        Assert.Equal("user-provided", hit.Provenance);
        Assert.Contains("PostgreSQL", hit.Snippet);
    }
}
