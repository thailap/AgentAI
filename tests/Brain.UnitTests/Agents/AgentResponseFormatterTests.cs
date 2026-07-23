using System.Collections.Generic;
using Brain.Worker.Agents;
using Xunit;

namespace Brain.UnitTests.Agents;

public class AgentResponseFormatterTests
{
    [Fact]
    public void Format_CompletedResult_ReturnsVietnameseFormattedTextWithNoRawMarkers()
    {
        var result = new AgentResult(
            Agent: "code",
            Status: "completed",
            Summary: "Đã hoàn thành tái cấu trúc module orchestration.",
            RootCause: null,
            Actions: new[] { "Cập nhật Program.cs", "Chạy unit test" },
            NextAction: "Kiểm tra lại trên Portal UI.",
            EvidenceIds: new[] { "ev-123" },
            ApprovalPermission: null,
            TraceId: "trace-abc-123"
        );

        var output = AgentResponseFormatter.Format(result);

        Assert.Contains("Hoàn tất", output);
        Assert.Contains("Code Agent", output);
        Assert.Contains("Đã hoàn thành tái cấu trúc module orchestration.", output);
        Assert.Contains("Cập nhật Program.cs", output);
        Assert.Contains("Kiểm tra lại trên Portal UI.", output);
        Assert.Contains("ev-123", output);
        Assert.Contains("trace-abc-123", output);
        Assert.DoesNotContain("stdout=", output);
        Assert.DoesNotContain("worker-error=", output);
    }

    [Fact]
    public void Format_FailedResult_IncludesVietnameseProblemRootCauseAndNextAction()
    {
        var result = new AgentResult(
            Agent: "antti",
            Status: "failed",
            Summary: "Không thể biên dịch dự án Brain.Worker.",
            RootCause: "Lỗi cú pháp tại dòng 150 trong Program.cs",
            Actions: new[] { "Thử build với dotnet build" },
            NextAction: "Sửa lỗi cú pháp và chạy lại.",
            EvidenceIds: new[] { "ev-err-456" },
            ApprovalPermission: null,
            TraceId: "trace-fail-999"
        );

        var output = AgentResponseFormatter.Format(result);

        Assert.Contains("Thất bại", output);
        Assert.Contains("Antti Agent", output);
        Assert.Contains("Không thể biên dịch dự án Brain.Worker.", output);
        Assert.Contains("Lỗi cú pháp tại dòng 150 trong Program.cs", output);
        Assert.Contains("Sửa lỗi cú pháp và chạy lại.", output);
        Assert.DoesNotContain("stdout=", output);
    }

    [Fact]
    public void Format_ApprovalRequiredResult_IncludesPermissionAndInboxInstruction()
    {
        var result = new AgentResult(
            Agent: "code",
            Status: "approval_required",
            Summary: "Yêu cầu quyền unsandboxed để thực thi lệnh dotnet test.",
            RootCause: null,
            Actions: System.Array.Empty<string>(),
            NextAction: "Duyệt yêu cầu trong Approval Inbox.",
            EvidenceIds: System.Array.Empty<string>(),
            ApprovalPermission: "unsandboxed",
            TraceId: "trace-app-001"
        );

        var output = AgentResponseFormatter.Format(result);

        Assert.Contains("Cần phê duyệt", output);
        Assert.Contains("Code Agent", output);
        Assert.Contains("unsandboxed", output);
        Assert.Contains("Approval Inbox", output);
    }

    [Fact]
    public void Parse_RawReportWithRepeatedPathsAndStdoutMarkers_FiltersOutRawNoiseAndDuplicatePaths()
    {
        var rawReport = """
            route=agy-approved
            stdout=d:\project\aggrow\agentai\src\Brain.Worker\Program.cs
            d:\project\aggrow\agentai\src\Brain.Worker\Program.cs
            d:\project\aggrow\agentai\src\Brain.Worker\Program.cs
            Đã cập nhật file và xác nhận không còn lỗi.
            worker=astra-local
            """;

        var result = AgentResult.Parse(rawReport, defaultAgent: "astra", traceId: "trace-clean-1");
        var formatted = AgentResponseFormatter.Format(result);

        Assert.DoesNotContain("stdout=", formatted);
        Assert.DoesNotContain("route=", formatted);
        Assert.DoesNotContain("worker=", formatted);
        Assert.Contains("Đã cập nhật file và xác nhận không còn lỗi.", formatted);

        // Ensure duplicated path line isn't spammed multiple times in formatted text
        var pathCount = System.Text.RegularExpressions.Regex.Matches(formatted, @"Program\.cs").Count;
        Assert.True(pathCount <= 1, $"Expected at most 1 occurrence of repeated path line, but found {pathCount}");
    }

    [Fact]
    public void Parse_RunnerUnavailableReport_ReturnsBlockedResultWithTraceId()
    {
        var rawReport = "runner-unavailable:AGY_NOT_READY\nAGY runner is not healthy";

        var result = AgentResult.Parse(rawReport, defaultAgent: "antti", traceId: "trace-unavail-77");
        var formatted = AgentResponseFormatter.Format(result);

        Assert.Equal("blocked", result.Status);
        Assert.Equal("trace-unavail-77", result.TraceId);
        Assert.Contains("Tạm dừng", formatted);
        Assert.Contains("AGY_NOT_READY", formatted);
    }
}
