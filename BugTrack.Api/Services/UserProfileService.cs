using BugTrack.Api.Data;
using Microsoft.EntityFrameworkCore;
using BugTrack.Api.Entities;

namespace BugTrack.Api.Services;

public sealed record UserProfile(string Name, string Role, Guid? TeamId)
{
    public string HomePath => Role switch
    {
        nameof(Admin) => "/admin/index.html",
        "QA" => "/main-page-QA/index.html",
        _ when TeamId.HasValue => "/main-page-develop/index.html",
        _ => "/main-page-w-team/index.html"
    };
}

public interface IUserProfileService
{
    Task<UserProfile?> GetAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class UserProfileService(ApplicationDbContext db) : IUserProfileService
{
    public async Task<UserProfile?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var admin = await db.Admins
            .Where(user => user.Id == userId && user.DeactivatedAt == null)
            .Select(user => new UserProfile(user.Name, nameof(Admin), null))
            .SingleOrDefaultAsync(cancellationToken);

        if (admin is not null)
            return admin;

        var developer = await db.Developers
            .Where(d => d.Id == userId && d.DeactivatedAt == null)
            .Select(d => new
            {
                d.Name,
                d.TeamId,
                LedTeamId = d.LedTeam == null ? (Guid?)null : d.LedTeam.Id
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (developer is not null)
        {
            return new UserProfile(
                developer.Name,
                developer.LedTeamId.HasValue ? "Captain" : "Developer",
                developer.LedTeamId ?? developer.TeamId);
        }

        return await db.QAs
            .Where(qa => qa.Id == userId && qa.DeactivatedAt == null)
            .Select(qa => new UserProfile(qa.Name, "QA", null))
            .SingleOrDefaultAsync(cancellationToken);
    }
}