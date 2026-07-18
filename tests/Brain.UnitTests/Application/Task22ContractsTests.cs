using Brain.Application;
using Brain.Application.Projects;
using Brain.Application.Auth;
using Brain.Domain.Projects;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Application;

public sealed class Task22ContractsTests
{
    [Fact]
    public void Result_exposes_success_and_problem_error()
    {
        var result = Result<Project>.Failure(new ProblemError("not_found", "Project was not found"));
        Assert.False(result.IsSuccess);
        Assert.Equal("not_found", result.Error!.Code);
    }

    [Fact]
    public async Task ListProjects_returns_only_repository_scope()
    {
        var workspace = new WorkspaceId(Guid.NewGuid());
        var project = Project.Create(new ProjectId(Guid.NewGuid()), workspace, "Demo", "demo");
        var repo = new StubRepository(project);
        var result = await new ListProjects(repo).ExecuteAsync(new AuthorizationContext(new ClientId(Guid.NewGuid()), workspace, new HashSet<ProjectId>{project.Id}, new HashSet<string>()));
        Assert.True(result.IsSuccess);
        Assert.Single(result.Value!);
    }

    private sealed class StubRepository(Project project) : IProjectRepository
    {
        public Task AddAsync(Project p, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<Project>> ListAsync(WorkspaceId w, AuthorizationContext a, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Project>>(new[] { project });
    }
}
