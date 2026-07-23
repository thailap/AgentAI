using Brain.Application.Governance;
using Brain.Infrastructure.Governance;
using Npgsql;

namespace Brain.IntegrationTests.Governance;

public sealed class PostgresApprovalStoreTests
{
    private const string ConnectionString = "Host=localhost;Port=5432;Database=brain;Username=brain;Password=brain";
    [Fact]
    public async Task Persists_idempotent_request_and_append_only_decisions_with_project_isolation()
    {
        var workspaceId = Guid.NewGuid();
        var store = new PostgresApprovalStore(ConnectionString);
        await store.InitializeAsync();
        var actionHash = ApprovalActionHash.Compute(workspaceId, "agentai", ApprovalActionType.Skill, "nanobot-skill");
        var draft = new ApprovalRequestDraft(
            workspaceId, "agentai", "trace-gov-1", "corr-gov-1", ApprovalActionType.Skill,
            actionHash, "nanobot-skill", "human-owner", "Review package", null, $"request-key-{workspaceId:N}", DateTimeOffset.UtcNow);

        try
        {
            var first = await store.CreateAsync(draft);
            var duplicate = await store.CreateAsync(draft);
            var approved = await store.DecideAsync(new(
                first.Id, workspaceId, "agentai", ApprovalStatus.Approved, actionHash,
                "human-owner", "Approved after review", "skill:remove:nanobot", $"decision-key-{workspaceId:N}", DateTimeOffset.UtcNow));

            var afterRestart = new PostgresApprovalStore(ConnectionString);
            var visible = await afterRestart.ListAsync(workspaceId, "agentai");
            var crossProject = await afterRestart.ListAsync(workspaceId, "other-project");
            var decisions = await afterRestart.ListDecisionsAsync(workspaceId, "agentai", first.Id);

            Assert.Equal(first.Id, duplicate.Id);
            Assert.Equal(ApprovalStatus.Approved, approved.Request.Status);
            Assert.Single(visible);
            Assert.Empty(crossProject);
            Assert.Single(decisions);
            Assert.Equal("human-owner", decisions[0].Actor);
            Assert.Equal("skill:remove:nanobot", decisions[0].RollbackReference);
        }
        finally
        {
            await CleanupScopeAsync(workspaceId);
        }
    }

    private static async Task CleanupScopeAsync(Guid workspaceId)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("DELETE FROM approval_decisions WHERE workspace_id=@workspace; DELETE FROM approval_requests WHERE workspace_id=@workspace;", connection);
        command.Parameters.AddWithValue("workspace", workspaceId);
        await command.ExecuteNonQueryAsync();
    }
}
