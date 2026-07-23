using Brain.Domain.Projects;
using Brain.Domain.Workspaces;
using Brain.SharedKernel.Ids;
using Microsoft.EntityFrameworkCore;

namespace Brain.Infrastructure.Persistence;

public static class WorkspaceScopeSeeder
{
    public static async Task SeedAsync(BrainDbContext db, CancellationToken ct = default)
    {
        await db.Database.EnsureCreatedAsync(ct);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS workspaces ("Id" uuid PRIMARY KEY, "Name" text NOT NULL, "Slug" text NOT NULL);
            CREATE TABLE IF NOT EXISTS projects ("Id" uuid PRIMARY KEY, "WorkspaceId" uuid NOT NULL, "Name" text NOT NULL, "Slug" text NOT NULL);
            CREATE UNIQUE INDEX IF NOT EXISTS ix_projects_workspace_id_slug ON projects ("WorkspaceId", "Slug");
            """, ct);
        var workspaceId = new WorkspaceId(Guid.Parse("00000000-0000-0000-0000-000000000001"));
        var secondWorkspaceId = new WorkspaceId(Guid.Parse("00000000-0000-0000-0000-000000000002"));
        if (!await db.Workspaces.AnyAsync(x => x.Id == workspaceId, ct))
            db.Workspaces.Add(Workspace.Create(workspaceId, "Astra Workspace", "astra-workspace"));
        if (!await db.Workspaces.AnyAsync(x => x.Id == secondWorkspaceId, ct))
            db.Workspaces.Add(Workspace.Create(secondWorkspaceId, "Nanobot Lab", "nanobot-lab"));

        var scopes = new[]
        {
            (workspaceId, new ProjectId(Guid.Parse("00000000-0000-0000-0000-000000000101")), "Astra Global", "astra-global"),
            (workspaceId, new ProjectId(Guid.Parse("00000000-0000-0000-0000-000000000102")), "Nanobot Upgrade", "nanobot-upgrade"),
            (secondWorkspaceId, new ProjectId(Guid.Parse("00000000-0000-0000-0000-000000000201")), "Nanobot Sandbox", "nanobot-sandbox"),
        };
        foreach (var (owner, id, name, slug) in scopes)
            if (!await db.Projects.AnyAsync(x => x.Id == id, ct))
                db.Projects.Add(Project.Create(id, owner, name, slug));
        await db.SaveChangesAsync(ct);
    }
}
