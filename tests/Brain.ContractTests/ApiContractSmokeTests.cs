using Xunit;

namespace Brain.ContractTests;

public sealed class ApiContractSmokeTests
{
    [Fact]
    public void HealthEndpointContractIsDeclared()
    {
        var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(repoRoot, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("/health/live", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/tasks", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/runtime/summary", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/tasks/{id}/retry", program, StringComparison.Ordinal);
        Assert.Contains("activeWorkers", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/conversations/messages", program, StringComparison.Ordinal);
        Assert.Contains("ConversationMessageRequest", program, StringComparison.Ordinal);
        Assert.Contains("StatusMessage", program, StringComparison.Ordinal);
        Assert.Contains("Idempotency-Key", program, StringComparison.Ordinal);
        Assert.Contains("AddProblemDetails", program, StringComparison.Ordinal);
        Assert.Contains("/openapi/v1.json", program, StringComparison.Ordinal);
        Assert.Contains("/scalar", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Task_idempotency_contract_requires_redis_and_readiness_health()
    {
        var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(repoRoot, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("RedisIdempotencyStore", program, StringComparison.Ordinal);
        Assert.Contains("IIdempotencyStore", program, StringComparison.Ordinal);
        Assert.Contains("/health/ready", program, StringComparison.Ordinal);
        Assert.DoesNotContain("ConcurrentDictionary", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Conversation_contract_exposes_traceable_queue_and_result_fields()
    {
        var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(repoRoot, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("ConversationMessageResponse", program, StringComparison.Ordinal);
        Assert.Contains("ConversationId", program, StringComparison.Ordinal);
        Assert.Contains("TaskId", program, StringComparison.Ordinal);
        Assert.Contains("evidenceReferences", program, StringComparison.Ordinal);
        Assert.Contains("Tin nhắn đã được tiếp nhận", program, StringComparison.Ordinal);
        Assert.DoesNotContain("Tin nháº¯n", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Provider_settings_contract_exposes_safe_configuration_and_connection_test_routes()
    {
        var repoRoot = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(repoRoot, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("/api/v1/providers", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/providers/{id}/test", program, StringComparison.Ordinal);
        Assert.Contains("IProviderSettingsStore", program, StringComparison.Ordinal);
        Assert.DoesNotContain("SecretReference =", program, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Repository root could not be located.");
    }
}
