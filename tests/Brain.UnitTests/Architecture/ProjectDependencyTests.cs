using Xunit;
using System.Xml.Linq;

namespace Brain.UnitTests.Architecture;

public sealed class ProjectDependencyTests
{
    [Fact]
    public void Required_projects_exist()
    {
        var root = FindRepositoryRoot();
        var required = new[]
        {
            "src/Brain.SharedKernel/Brain.SharedKernel.csproj",
            "src/Brain.Domain/Brain.Domain.csproj",
            "src/Brain.Application/Brain.Application.csproj",
            "src/Brain.Infrastructure/Brain.Infrastructure.csproj",
            "src/Brain.Api/Brain.Api.csproj",
            "src/Brain.Mcp/Brain.Mcp.csproj"
        };

        Assert.All(required, relative => Assert.True(File.Exists(Path.Combine(root, relative)), relative));
    }

    [Fact]
    public void Api_and_mcp_do_not_reference_infrastructure()
    {
        var root = FindRepositoryRoot();
        foreach (var project in new[] { "Brain.Api", "Brain.Mcp" })
        {
            var content = File.ReadAllText(Path.Combine(root, "src", project, project + ".csproj"));
            Assert.DoesNotContain("Brain.Infrastructure", content, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Project_dependency_matrix_is_enforced()
    {
        var root = FindRepositoryRoot();
        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Brain.Domain"] = ["Brain.SharedKernel"],
            ["Brain.Application"] = ["Brain.Domain", "Brain.SharedKernel"],
            ["Brain.Infrastructure"] = ["Brain.Application", "Brain.Domain"],
            ["Brain.Api"] = ["Brain.Application", "Brain.SharedKernel"],
            ["Brain.Mcp"] = ["Brain.Application", "Brain.SharedKernel"]
        };

        foreach (var (project, allowed) in expected)
        {
            var path = Path.Combine(root, "src", project, project + ".csproj");
            var references = XDocument.Load(path).Descendants("ProjectReference")
                .Select(x => Path.GetFileNameWithoutExtension((string?)x.Attribute("Include") ?? string.Empty))
                .ToHashSet(StringComparer.Ordinal);
            Assert.Equal(allowed.OrderBy(x => x), references.OrderBy(x => x));
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Brain.slnx")))
            directory = directory.Parent;
        return directory?.FullName ?? AppContext.BaseDirectory;
    }
}
