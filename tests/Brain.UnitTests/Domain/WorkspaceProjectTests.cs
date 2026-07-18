using Brain.Domain.Projects;
using Brain.Domain.Workspaces;
using Brain.SharedKernel.Ids;
using Xunit;

namespace Brain.UnitTests.Domain;

public sealed class WorkspaceProjectTests
{
    [Fact] public void Workspace_factory_normalizes_slug() => Assert.Equal("acme-labs", Workspace.Create(new WorkspaceId(Guid.NewGuid()), "Acme Labs", " ACME-LABS ").Slug);
    [Fact] public void Blank_values_rejected() => Assert.Throws<ArgumentException>(() => Workspace.Create(new WorkspaceId(Guid.NewGuid()), " ", "x"));
    [Fact] public void Project_requires_workspace() => Assert.Equal(Guid.Empty, Project.Create(new ProjectId(Guid.NewGuid()), new WorkspaceId(Guid.Empty), "P", "p").WorkspaceId.Value);
}
