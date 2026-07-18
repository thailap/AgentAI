using System.Text.Json;

namespace Brain.Mcp.Contracts;

public sealed record McpTool(string Name, string Description, object InputSchema, bool Mutating = false);

public static class McpToolCatalog
{
    private static readonly object Scope = new { type = "object", required = new[] { "workspaceId" }, properties = new { workspaceId = new { type = "string", format = "uuid" }, projectId = new { type = "string", format = "uuid" }, correlationId = new { type = "string", maxLength = 128 } }, additionalProperties = false };
    private static readonly object Write = new { type = "object", required = new[] { "workspaceId", "projectId", "idempotencyKey" }, properties = new { workspaceId = new { type = "string", format = "uuid" }, projectId = new { type = "string", format = "uuid" }, idempotencyKey = new { type = "string", minLength = 8, maxLength = 128 }, content = new { type = "string", maxLength = 20000 }, correlationId = new { type = "string", maxLength = 128 } }, additionalProperties = false };
    public static IReadOnlyList<McpTool> All { get; } =
    [
        new("list_projects", "List projects visible to the scoped client", Scope),
        new("get_project_context", "Read project context within the explicit scope", Scope),
        new("search_knowledge", "Search indexed knowledge in the scoped project", Scope),
        new("get_effective_rules", "Read effective rules for the scoped project", Scope),
        new("get_task", "Read a task in the scoped project", Scope),
        new("create_task_draft", "Create a controlled task draft", Write, true),
        new("append_task_note", "Append a bounded note to a task", Write, true),
        new("report_evidence", "Report bounded evidence for a task", Write, true)
    ];
    public static bool IsAllowed(string name) => All.Any(x => x.Name == name);
    public static object ListResult() => new { tools = All };
}

public sealed record McpCallRequest(string Name, JsonElement Arguments);
public sealed record McpError(string Code, string Message);
