using System.Data;
using BugTrack.Api.Data;
using BugTrack.Api.DTOs.Admin;
using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public interface IAdminDashboardService
{
    Task<AdminDashboardResponse?> GetAsync(
        Guid adminId, CancellationToken cancellationToken);
}

public sealed class AdminDashboardService(ApplicationDbContext db)
    : IAdminDashboardService
{
    public async Task<AdminDashboardResponse?> GetAsync(
        Guid adminId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);

        var adminName = await db.Admins
            .Where(admin => admin.Id == adminId && admin.DeactivatedAt == null)
            .Select(admin => admin.Name)
            .SingleOrDefaultAsync(cancellationToken);

        if (adminName is null)
            return null;

        var users = await db.Developers
            .Where(developer => developer.DeactivatedAt == null)
            .OrderBy(developer => developer.Name)
            .ThenBy(developer => developer.Id)
            .Select(developer => new AdminUserListItem(
                developer.Id,
                developer.Name,
                developer.Login,
                developer.LedTeam != null ? "Captain" : nameof(Developer),
                developer.LedTeam != null
                    ? developer.LedTeam.ProjectId
                    : developer.Team != null ? developer.Team.ProjectId : (Guid?)null,
                developer.LedTeam != null
                    ? developer.LedTeam.Project.Name
                    : developer.Team != null ? developer.Team.Project.Name : null))
            .ToListAsync(cancellationToken);

        var testers = await db.QAs
            .Where(tester => tester.DeactivatedAt == null)
            .OrderBy(tester => tester.Name)
            .ThenBy(tester => tester.Id)
            .Select(tester => new AdminUserListItem(
                tester.Id,
                tester.Name,
                tester.Login,
                nameof(QA),
                null,
                null))
            .ToListAsync(cancellationToken);

        var projects = await db.Projects
            .OrderBy(project => project.Name)
            .ThenBy(project => project.Id)
            .Select(project => new AdminProjectListItem(
                project.Id,
                project.Name,
                project.Description,
                project.Team == null
                    ? 0
                    : (project.Team.Leader.DeactivatedAt == null ? 1 : 0)
                        + project.Team.Members.Count(member =>
                            member.Id != project.Team.LeaderId
                            && member.DeactivatedAt == null)))
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new AdminDashboardResponse(adminName, users, testers, projects);
    }
}