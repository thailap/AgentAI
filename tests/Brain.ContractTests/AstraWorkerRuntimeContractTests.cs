using Xunit;

namespace Brain.ContractTests;

public sealed class AstraWorkerRuntimeContractTests
{
    [Fact]
    public void Worker_initializes_the_knowledge_store_before_accepting_chat_tasks()
    {
        var root = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(root, "src", "Brain.Worker", "Program.cs"));
        Assert.Contains("GetRequiredService<PostgresDocumentStore>().InitializeAsync", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Worker_options_supports_configurable_worker_id_prefix_for_multi_worker_runtime()
    {
        var root = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(root, "src", "Brain.Worker", "Program.cs"));
        Assert.Contains("public string? WorkerId { get; init; }", program, StringComparison.Ordinal);
        Assert.Contains("_workerIdPrefix", program, StringComparison.Ordinal);
    }

    [Fact]
    public void Worker_provides_telemetry_metrics_for_multi_worker_runtime()
    {
        var root = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(root, "src", "Brain.Worker", "Program.cs"));
        Assert.Contains("long FailedCount", program, StringComparison.Ordinal);
        Assert.Contains("DateTimeOffset? CurrentTaskStartedAtUtc", program, StringComparison.Ordinal);
        Assert.Contains("TotalFailedTasks", program, StringComparison.Ordinal);
        Assert.Contains("ActiveSlotCount", program, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
