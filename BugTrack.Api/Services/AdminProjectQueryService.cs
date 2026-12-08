using BugTrack.Api.Data;
using BugTrack.Api.DTOs.Admin;
using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public interface IAdminProjectQueryService
{
    Task<AdminProjectDetailsResponse?> GetAsync(
        Guid projectId, CancellationToken cancellationToken);
}

public sealed class AdminProjectQueryService(ApplicationDbContext db)
    : IAdminProjectQueryService
{
    public Task<AdminProjectDetailsResponse?> GetAsync(
        Guid projectId, CancellationToken cancellationToken)
    {
        return db.Projects
            .AsNoTracking()
            .Where(project => project.Id == projectId)
            .Select(project => new AdminProjectDetailsResponse(
                project.Id,
                project.Name,
                db.Developers
                    .Where(developer =>
                        project.Team != null
                        && developer.DeactivatedAt == null
                        && (developer.TeamId == project.Team.Id
                            || developer.Id == project.Team.LeaderId))
                    .OrderByDescending(developer => developer.Id == project.Team.LeaderId)
                    .ThenBy(developer => developer.Name)
                    .ThenBy(developer => developer.Id)
                    .Select(developer => new AdminProjectMemberItem(
                        developer.Id,
                        developer.Name,
                        developer.Id == project.Team.LeaderId
                            ? "Captain"
                            : nameof(Developer)))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }
}