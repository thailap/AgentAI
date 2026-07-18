using Brain.Application.Auth; using Brain.Application.Projects; using Brain.Domain.Projects; using Brain.SharedKernel.Ids; using Microsoft.EntityFrameworkCore;
namespace Brain.Infrastructure.Persistence;
public sealed class ProjectRepository(BrainDbContext db):IProjectRepository
{public async Task AddAsync(Project p,CancellationToken ct=default){db.Projects.Add(p);await db.SaveChangesAsync(ct);} public async Task<IReadOnlyList<Project>> ListAsync(WorkspaceId w,AuthorizationContext a,CancellationToken ct=default)=>await db.Projects.AsNoTracking().Where(p=>p.WorkspaceId==w&&a.WorkspaceId==w&&(a.Projects.Count==0||a.Projects.Contains(p.Id))).ToListAsync(ct);}
