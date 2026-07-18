using System.Text.Json;
using Brain.Mcp.Contracts;

// Minimal JSON-lines stdio host. Application services are injected by the process host.
if (args.Contains("--stdio"))
{
    await foreach (var line in ReadLinesAsync())
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        var method = root.TryGetProperty("method", out var m) ? m.GetString() : null;
        object result = method switch
        {
            "initialize" => new { protocolVersion = "2025-06-18", capabilities = new { tools = new { } }, serverInfo = new { name = "brain", version = "1.0" } },
            "tools/list" => McpToolCatalog.ListResult(),
            _ => new { error = new { code = "method_not_found", message = "Method is not supported" } }
        };
        var id = root.TryGetProperty("id", out var i) ? i : default;
        Console.WriteLine(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }));
        await Console.Out.FlushAsync();
    }
}

static async IAsyncEnumerable<string> ReadLinesAsync()
{
    string? line; while ((line = await Console.In.ReadLineAsync()) is not null) yield return line;
}
