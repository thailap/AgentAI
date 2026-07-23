using Brain.Application.Orchestration;
using Brain.Infrastructure.Orchestration;
using Brain.Worker.Agents;
using Xunit;

namespace Brain.UnitTests.Orchestration;

public class PermissionRecoveryTests
{
    [Theory]
    [InlineData("Requires elevated permission to proceed.", true, "unsandboxed")]
    [InlineData("permission-required:command", true, "command")]
    [InlineData("permission_required:write_file", true, "write_file")]
    [InlineData("requires permission: execute_url", true, "execute_url")]
    [InlineData("Sandbox restriction encountered", true, "unsandboxed")]
    [InlineData("Execution completed successfully.", false, "unsandboxed")]
    public void Permission_detection_and_extraction_work_as_expected(string report, bool expectedRequired, string expectedPermission)
    {
        var isRequired = AgyTaskExecutor.IsPermissionRequired(report);
        var extracted = AgyTaskExecutor.ExtractRequiredPermission(report);

        Assert.Equal(expectedRequired, isRequired);
        if (expectedRequired)
        {
            Assert.Equal(expectedPermission, extracted);
        }
    }

    [Theory]
    [InlineData("Task payload\npermission-approved:unsandboxed", null, true)]
    [InlineData("Task payload\npermission-approved:command", "command", true)]
    [InlineData("Task payload\npermission-approved:command", "write_file", true)] // any permission-approved tag enables approval
    [InlineData("Task payload\npermission-approved:*", "any_perm", true)]
    [InlineData("Task payload without approval", "command", false)]
    public void IsPermissionApproved_evaluates_approval_tags_correctly(string payload, string? targetPermission, bool expectedApproved)
    {
        var approved = AgyTaskExecutor.IsPermissionApproved(payload, targetPermission);
        Assert.Equal(expectedApproved, approved);
    }

    [Fact]
    public async Task ApprovePermissionAsync_adds_approved_tag_and_requeues_task()
    {
        var file = Path.GetTempFileName();
        try
        {
            var queue = new FileTaskQueue(file);
            var workspaceId = Guid.NewGuid();
            var projectId = "proj-recovery-1";
            var task = new OrchestrationTask("task-100", workspaceId, projectId, "Blocked command payload", TaskState.blocked);

            await queue.EnqueueAsync(task);

            // Transition state to blocked to simulate permission block
            await queue.SetStateAsync("task-100", "worker-1", TaskState.blocked);

            var approved = await queue.ApprovePermissionAsync("task-100", workspaceId, projectId, "command");
            Assert.True(approved);

            var snapshot = await queue.SnapshotAsync();
            var updatedTask = Assert.Single(snapshot);
            Assert.Equal(TaskState.queued, updatedTask.State);
            Assert.Null(updatedTask.WorkerId);
            Assert.Contains("permission-approved:command", updatedTask.Payload);
        }
        finally
        {
            if (File.Exists(file)) File.Delete(file);
        }
    }
}
