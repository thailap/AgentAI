using Brain.Application.Projects;
using Xunit;

namespace Brain.UnitTests.Projects;

public sealed class LocalProjectMappingServiceTests
{
    [Fact]
    public async Task Equivalent_windows_paths_resolve_to_the_same_persisted_project()
    {
        var store = new MemoryStore();
        var service = new LocalProjectMappingService(store);
        var workspace = Guid.NewGuid();

        var first = await service.ResolveAsync(workspace, @"D:\Project\AGGROW\AGENTAI\", "AGENTAI");
        var second = await service.ResolveAsync(workspace, "d:/project/aggrow/agentai", "AGENTAI");

        Assert.Equal(first.ProjectId, second.ProjectId);
        Assert.Equal("d:/project/aggrow/agentai", first.NormalizedPath);
        Assert.Equal("agentai", first.Slug);
    }

    [Fact]
    public async Task Mapping_requires_workspace_path_and_name()
    {
        var service = new LocalProjectMappingService(new MemoryStore());
        await Assert.ThrowsAsync<ArgumentException>(() => service.ResolveAsync(Guid.Empty, "", ""));
    }

    private sealed class MemoryStore : ILocalProjectMappingStore
    {
        private readonly Dictionary<(Guid, string), LocalProjectMapping> mappings = [];
        public Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default)
        {
            var key = (workspaceId, normalizedPath);
            if (!mappings.TryGetValue(key, out var mapping)) mappings[key] = mapping = new(Guid.NewGuid(), workspaceId, normalizedPath, name, slug, DateTimeOffset.UtcNow);
            return Task.FromResult(mapping);
        }
    }
}
