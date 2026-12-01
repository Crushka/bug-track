using BugTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record UserProfile(string Name, string Role, Guid? TeamId)
{
    public string HomePath => Role switch
    {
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
        var developer = await db.Developers
            .Where(d => d.Id == userId)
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
            .Where(qa => qa.Id == userId)
            .Select(qa => new UserProfile(qa.Name, "QA", null))
            .SingleOrDefaultAsync(cancellationToken);
    }
}