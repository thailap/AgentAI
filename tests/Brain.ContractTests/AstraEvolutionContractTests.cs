using Xunit;

namespace Brain.ContractTests;

public sealed class AstraEvolutionContractTests
{
    [Fact]
    public void Api_declares_global_profile_event_and_research_routes()
    {
        var root = FindRepositoryRoot(AppContext.BaseDirectory);
        var program = File.ReadAllText(Path.Combine(root, "src", "Brain.Api", "Program.cs"));

        Assert.Contains("/api/v1/astra/evolution", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/astra/evolution/events", program, StringComparison.Ordinal);
        Assert.Contains("/api/v1/astra/research", program, StringComparison.Ordinal);
        Assert.Contains("IAstraEvolutionStore", program, StringComparison.Ordinal);
        Assert.Contains("EvidenceReference", program, StringComparison.Ordinal);
        Assert.Contains("Idempotency-Key", program, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root could not be located.");
    }
}
