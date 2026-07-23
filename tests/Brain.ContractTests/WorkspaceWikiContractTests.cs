using Xunit;

namespace Brain.ContractTests;

public sealed class WorkspaceWikiContractTests
{
    [Fact]
    public void Workspace_and_wiki_endpoints_are_declared_with_nested_scope()
    {
        var program = File.ReadAllText(Path.Combine(FindRepositoryRoot(AppContext.BaseDirectory), "src", "Brain.Api", "Program.cs"));

        Assert.Contains("/api/v1/workspaces", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/workspaces/{workspaceId:guid}/projects", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/knowledge/documents", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/knowledge/documents/{id:guid}", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/knowledge/documents/import", program, StringComparison.Ordinal);
        Assert.Contains("WikiImportRequest", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Wiki_contract_keeps_scope_in_every_document_query()
    {
        var program = File.ReadAllText(Path.Combine(FindRepositoryRoot(AppContext.BaseDirectory), "src", "Brain.Api", "Program.cs"));

        Assert.Contains("EnsureProjectScopeAsync", program, StringComparison.Ordinal);
        Assert.Contains("KnowledgeDocumentScopeQuery scope", program, StringComparison.Ordinal);
        Assert.Contains("scope.WorkspaceId", program, StringComparison.Ordinal);
        Assert.Contains("scope.ProjectId", program, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Repository root could not be located.");
    }
}
