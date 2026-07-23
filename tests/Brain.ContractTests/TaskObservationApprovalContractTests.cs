using Xunit;

namespace Brain.ContractTests;

public sealed class TaskObservationApprovalContractTests
{
    [Fact]
    public void Task_observation_and_Codex_decision_endpoints_are_declared_without_agy_pass_endpoint()
    {
        var root = FindRepositoryRoot();
        var source = File.ReadAllText(Path.Combine(root, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("/api/v1/tasks", source, StringComparison.Ordinal);
        Assert.Contains("/codex-decision", source, StringComparison.Ordinal);
        Assert.Contains("CodexTaskDecisionRequest", source, StringComparison.Ordinal);
        Assert.Contains("title = TextSanitizer.RepairMojibake(TaskTitle(task.Payload))", source, StringComparison.Ordinal);
        Assert.Contains("Split(':', 4)", source, StringComparison.Ordinal);
        Assert.Contains("Problem", source, StringComparison.Ordinal);
        Assert.DoesNotContain("/agy-pass", source, StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root was not found.");
    }
}
