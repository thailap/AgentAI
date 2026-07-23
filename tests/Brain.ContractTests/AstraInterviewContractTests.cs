using Xunit;

namespace Brain.ContractTests;

public sealed class AstraInterviewContractTests
{
    [Fact]
    public void Api_and_bootstrap_declare_durable_interview_runtime()
    {
        var root = FindRoot();
        var api = File.ReadAllText(Path.Combine(root, "src", "Brain.Api", "Program.cs"));
        var bootstrap = File.ReadAllText(Path.Combine(root, "src", "Brain.Bootstrap", "Program.cs"));

        Assert.Contains("/api/v1/astra/interviews/active", api, StringComparison.Ordinal);
        Assert.Contains("/api/v1/astra/interviews/{id:guid}/answers", api, StringComparison.Ordinal);
        Assert.Contains("PostgresAstraInterviewStore", bootstrap, StringComparison.Ordinal);
        Assert.Contains("GetRequiredService<PostgresAstraInterviewStore>().InitializeAsync", bootstrap, StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
