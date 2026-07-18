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
