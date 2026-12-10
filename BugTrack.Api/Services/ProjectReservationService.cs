using BugTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum ProjectReservationResult
{
    Updated,
    NotFound,
    Forbidden,
    Occupied
}

public sealed class ProjectReservationService(ApplicationDbContext db)
{
    public Task<ProjectReservationResult> ReserveAsync(
        Guid projectId, Guid qaId, CancellationToken ct) =>
        ChangeAsync(projectId, qaId, qaId, ct);

    public Task<ProjectReservationResult> ReleaseAsync(
        Guid projectId, Guid qaId, CancellationToken ct) =>
        ChangeAsync(projectId, qaId, null, ct);

    private async Task<ProjectReservationResult> ChangeAsync(
        Guid projectId, Guid qaId, Guid? testerId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await TeamMembershipLocks.LockUserAsync(db, qaId, ct);

        if (!await db.QAs.AnyAsync(qa => qa.Id == qaId && qa.DeactivatedAt == null, ct))
            return ProjectReservationResult.Forbidden;

        var project = db.Projects.Where(candidate => candidate.Id == projectId);

        var updated = await project
            .Where(candidate => candidate.TesterId == null || candidate.TesterId == qaId)
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(candidate => candidate.TesterId, testerId), ct);

        if (updated > 0)
        {
            await tx.CommitAsync(ct);
            return ProjectReservationResult.Updated;
        }

        return await project.AnyAsync(ct)
            ? ProjectReservationResult.Occupied
            : ProjectReservationResult.NotFound;
    }
}