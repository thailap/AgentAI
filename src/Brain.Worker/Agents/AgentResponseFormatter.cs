using System.Text.RegularExpressions;

namespace Brain.Worker.Agents;

public static class AgentResponseFormatter
{
    public static string Format(AgentResult result)
    {
        var agent = result.Agent.Equals("code", StringComparison.OrdinalIgnoreCase) ? "Code Agent" : result.Agent.Equals("antti", StringComparison.OrdinalIgnoreCase) ? "Antti Agent" : "Astra";
        var status = result.Status switch { "completed" => "Hoàn tất", "approval_required" => "Cần phê duyệt", "blocked" => "Tạm dừng", "failed" => "Thất bại", _ => "Đang xử lý" };
        var output = $"{agent} · {status}\n\n{Clean(result.Summary)}";
        if (!string.IsNullOrWhiteSpace(result.RootCause)) output += $"\n\nNguyên nhân:\n{Clean(result.RootCause)}";
        if (result.Actions.Count > 0) output += $"\n\nĐã thực hiện:\n- {string.Join("\n- ", result.Actions.Select(Clean))}";
        if (!string.IsNullOrWhiteSpace(result.NextAction)) output += $"\n\nBước tiếp theo: {Clean(result.NextAction)}";
        if (!string.IsNullOrWhiteSpace(result.ApprovalPermission)) output += $"\n\nQuyền yêu cầu: {result.ApprovalPermission}. Vui lòng xử lý trong Approval Inbox.";
        if (result.EvidenceIds.Count > 0) output += $"\n\nEvidence: {string.Join(", ", result.EvidenceIds)}";
        return $"{output}\n\nTrace: {result.TraceId}";
    }

    private static string Clean(string value) => Regex.Replace(value, @"(?im)^\s*(stdout|stderr|route|worker)=.*$", string.Empty).Trim();
}
