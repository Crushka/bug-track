using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Data;

internal static class TeamMembershipLocks
{
    public static Task<int> LockTeamAsync(ApplicationDbContext db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Teams" WHERE "Id" = {id} FOR UPDATE""", ct);

    public static Task<int> LockUserAsync(ApplicationDbContext db, Guid id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Users" WHERE "Id" = {id} FOR UPDATE""", ct);
}