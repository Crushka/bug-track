using BugTrack.Api.Data;
using BugTrack.Api.DTOs.Projects;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum ProjectListScope
{
    Testing,
    Available
}

public sealed class ProjectQueryService(ApplicationDbContext db)
{
    public async Task<ProjectListResponse?> GetListAsync(
        Guid qaId, ProjectListScope scope, CancellationToken ct)
    {
        if (!await db.QAs.AnyAsync(qa => qa.Id == qaId, ct))
            return null;

        var projects = scope switch
        {
            ProjectListScope.Testing => db.Projects.Where(p => p.TesterId == qaId),
            ProjectListScope.Available => db.Projects.Where(p => p.TesterId == null),
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };

        var items = await projects
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new ProjectListItem(
                p.Id,
                p.Name,
                p.Description,
                p.Team == null
                    ? 0
                    : 1 + p.Team.Members.Count(member => member.Id != p.Team.LeaderId)))
            .ToListAsync(ct);

        return new ProjectListResponse(items);
    }
}