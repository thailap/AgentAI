using System.Text.RegularExpressions;

namespace Brain.Worker.Agents;

public sealed record AgentResult(
    string Agent,
    string Status,
    string Summary,
    string? RootCause,
    IReadOnlyList<string> Actions,
    string? NextAction,
    IReadOnlyList<string> EvidenceIds,
    string? ApprovalPermission,
    string TraceId)
{
    public static AgentResult Parse(string? rawReport, string defaultAgent, string traceId)
    {
        var raw = rawReport ?? string.Empty;
        var lines = raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var agent = lines.Any(x => x.Contains("antti", StringComparison.OrdinalIgnoreCase)) ? "antti" :
            lines.Any(x => x.Contains("codex", StringComparison.OrdinalIgnoreCase)) ? "code" : defaultAgent;
        var status = raw.Contains("permission-required", StringComparison.OrdinalIgnoreCase) ? "approval_required" :
            raw.Contains("runner-unavailable", StringComparison.OrdinalIgnoreCase) || raw.Contains("timeout", StringComparison.OrdinalIgnoreCase) ? "blocked" :
            raw.Contains("error", StringComparison.OrdinalIgnoreCase) || raw.Contains("failed", StringComparison.OrdinalIgnoreCase) ? "failed" : "completed";
        var clean = lines.Where(x => !x.StartsWith("stdout=", StringComparison.OrdinalIgnoreCase) &&
                                     !x.StartsWith("route=", StringComparison.OrdinalIgnoreCase) &&
                                     !x.StartsWith("worker=", StringComparison.OrdinalIgnoreCase))
            .GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => x.Key).Take(30).ToArray();
        var summary = clean.Length == 0 ? "Agent không trả về nội dung chi tiết." : string.Join("\n", clean);
        var permission = Regex.Match(raw, @"permission[-_]required[:\s]+([\w-]+)", RegexOptions.IgnoreCase).Groups[1].Value;
        return new(agent, status, summary, null, Array.Empty<string>(), null, Array.Empty<string>(), string.IsNullOrWhiteSpace(permission) ? null : permission, traceId);
    }
}
