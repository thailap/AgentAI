using System.Text.RegularExpressions;

namespace Brain.Application.Projects;

public sealed record LocalProjectMapping(Guid ProjectId, Guid WorkspaceId, string NormalizedPath, string Name, string Slug, DateTimeOffset MappedAt);

public interface ILocalProjectMappingStore
{
    Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string normalizedPath, string name, string slug, CancellationToken ct = default);
    Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default) => Task.FromResult<LocalProjectMapping?>(null);
}

public sealed class LocalProjectMappingService(ILocalProjectMappingStore store)
{
    public Task<LocalProjectMapping?> FindAsync(Guid workspaceId, string projectKey, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(projectKey)) return Task.FromResult<LocalProjectMapping?>(null);
        return store.FindAsync(workspaceId, projectKey.Trim(), ct);
    }

    public Task<LocalProjectMapping> ResolveAsync(Guid workspaceId, string localPath, string name, CancellationToken ct = default)
    {
        if (workspaceId == Guid.Empty || string.IsNullOrWhiteSpace(localPath) || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("WorkspaceId, localPath and name are required.");
        var normalizedPath = NormalizePath(localPath);
        var slug = Regex.Replace(name.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(slug)) slug = "local-project";
        return store.ResolveAsync(workspaceId, normalizedPath, name.Trim(), slug, ct);
    }

    public static string NormalizePath(string path) => path.Trim().Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
}
