using Brain.SharedKernel.Ids;
namespace Brain.Domain.Projects;
public sealed class Project
{
 public ProjectId Id { get; } public WorkspaceId WorkspaceId { get; } public string Name { get; } public string Slug { get; }
 private Project(ProjectId id,WorkspaceId workspaceId,string name,string slug){Id=id;WorkspaceId=workspaceId;Name=name;Slug=slug;}
 public static Project Create(ProjectId id,WorkspaceId workspaceId,string name,string slug){ if(string.IsNullOrWhiteSpace(name)||string.IsNullOrWhiteSpace(slug)) throw new ArgumentException("Name and slug are required"); return new(id,workspaceId,name.Trim(),slug.Trim().ToLowerInvariant().Replace(' ','-')); }
}
