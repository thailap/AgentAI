using System.Text.Json;
using Brain.Mcp.Contracts;

namespace Brain.Mcp.Tools;

public interface IMcpApplicationInvoker
{
    Task<object?> InvokeAsync(string toolName, JsonElement arguments, CancellationToken cancellationToken);
}

public sealed class McpToolDispatcher(IMcpApplicationInvoker invoker)
{
    public IReadOnlyList<McpTool> ListTools() => McpToolCatalog.All;
    public async Task<object> CallAsync(McpCallRequest request, CancellationToken ct = default)
    {
        if (!McpToolCatalog.IsAllowed(request.Name)) return new { isError = true, error = new McpError("tool_not_allowed", "Tool is not allowlisted") };
        try { return new { content = await invoker.InvokeAsync(request.Name, request.Arguments, ct) }; }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { return new { isError = true, error = new McpError("timeout", "Tool execution cancelled or timed out") }; }
        catch (Exception) { return new { isError = true, error = new McpError("internal_error", "Tool execution failed") }; }
    }
}
