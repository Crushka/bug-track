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
        if (!await db.QAs.AnyAsync(qa => qa.Id == qaId, ct))
            return ProjectReservationResult.Forbidden;

        var project = db.Projects.Where(p => p.Id == projectId);

        var updated = await project
            .Where(p => p.TesterId == null || p.TesterId == qaId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.TesterId, testerId), ct);

        if (updated > 0)
            return ProjectReservationResult.Updated;

        return await project.AnyAsync(ct)
            ? ProjectReservationResult.Occupied
            : ProjectReservationResult.NotFound;
    }
}