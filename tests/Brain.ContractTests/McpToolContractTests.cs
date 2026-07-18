using Brain.Mcp.Contracts;

namespace Brain.ContractTests;

public sealed class McpToolContractTests
{
    [Fact] public void Catalog_contains_only_scoped_allowlisted_tools()
    {
        Assert.Equal(8, McpToolCatalog.All.Count);
        Assert.DoesNotContain(McpToolCatalog.All, t => t.Name.Contains("shell", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(McpToolCatalog.All, t => t.Name.Contains("filesystem", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(McpToolCatalog.All, t => t.Name.Equals("pass", StringComparison.OrdinalIgnoreCase));
        Assert.All(McpToolCatalog.All, t => Assert.NotNull(t.InputSchema));
    }

    [Fact] public void Writes_are_explicitly_marked_mutating()
    {
        Assert.All(McpToolCatalog.All.Where(t => t.Name is "create_task_draft" or "append_task_note" or "report_evidence"), t => Assert.True(t.Mutating));
    }
}
