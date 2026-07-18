using Brain.SharedKernel.Ids;
namespace Brain.Domain.Workspaces;
public sealed class Workspace
{
    public WorkspaceId Id { get; }
    public string Name { get; }
    public string Slug { get; }
    private Workspace(WorkspaceId id, string name, string slug) => (Id, Name, Slug) = (id, name, slug);
    public static Workspace Create(WorkspaceId id, string name, string slug)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(slug)) throw new ArgumentException("Name and slug are required");
        return new(id, name.Trim(), slug.Trim().ToLowerInvariant().Replace(' ', '-'));
    }
}
