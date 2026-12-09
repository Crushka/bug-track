using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum AccountDeactivationResult
{
    Deactivated,
    NotFound,
    AlreadyDeactivated,
    TeamChanged
}

public interface IAccountDeactivationService
{
    Task<AccountDeactivationResult> DeactivateAsync(Guid userId, CancellationToken ct);
}

public sealed class AccountDeactivationService(
    ApplicationDbContext db,
    TeamMembershipService memberships,
    TimeProvider timeProvider) : IAccountDeactivationService
{
    public async Task<AccountDeactivationResult> DeactivateAsync(
        Guid userId, CancellationToken ct)
    {
        const int maxAttempts = 3;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var initialTeamId = await FindTeamIdAsync(userId, ct);

            if (initialTeamId is Guid teamId)
                await TeamMembershipLocks.LockTeamAsync(db, teamId, ct);

            await TeamMembershipLocks.LockUserAsync(db, userId, ct);

            var currentTeamId = await FindTeamIdAsync(userId, ct);

            if (currentTeamId != initialTeamId)
                continue;

            var user = await db.Users
                .SingleOrDefaultAsync(candidate => candidate.Id == userId, ct);

            if (user is null || (user is not Developer && user is not QA))
                return AccountDeactivationResult.NotFound;

            if (!user.IsActive())
                return AccountDeactivationResult.AlreadyDeactivated;

            if (user is Developer developer && currentTeamId is Guid developerTeamId)
            {
                var team = await db.Teams
                    .SingleAsync(candidate => candidate.Id == developerTeamId, ct);

                await memberships.RemoveDeveloperFromTeamAsync(
                    team, developer, orderSuccessorsById: true, ct);
            }
            else if (user is QA)
            {
                await db.Projects
                    .Where(project => project.TesterId == userId)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(project => project.TesterId, (Guid?)null), ct);
            }

            user.Deactivate(timeProvider.GetUtcNow().UtcDateTime);

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return AccountDeactivationResult.Deactivated;
        }

        return AccountDeactivationResult.TeamChanged;
    }

    private Task<Guid?> FindTeamIdAsync(Guid userId, CancellationToken ct) =>
        db.Developers
            .Where(developer => developer.Id == userId)
            .Select(developer => developer.LedTeam != null
                ? (Guid?)developer.LedTeam.Id
                : developer.TeamId)
            .SingleOrDefaultAsync(ct);
}