using BugTrack.Api.Data;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum TransferLeadershipStatus { Transferred, Forbidden, MemberNotFound, SameLeader }

public sealed class TeamMembershipService(ApplicationDbContext db)
{
    public async Task<bool> LeaveAsync(Guid teamId, Guid userId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var canLeave = await db.Teams.AnyAsync(team => team.Id == teamId
            && (team.LeaderId == userId || team.Members.Any(member => member.Id == userId)), ct);
        if (!canLeave) return false;

        await TeamMembershipLocks.LockTeamAsync(db, teamId, ct);
        await TeamMembershipLocks.LockUserAsync(db, userId, ct);

        var team = await db.Teams.SingleOrDefaultAsync(team => team.Id == teamId, ct);
        var developer = await db.Developers.SingleOrDefaultAsync(member => member.Id == userId, ct);
        if (team is null || developer is null
            || (team.LeaderId != userId && developer.TeamId != teamId))
        {
            return false;
        }

        await db.Notifications
            .Where(n => n.Type == NotificationType.ChatMessage && n.RecipientId == userId)
            .ExecuteDeleteAsync(ct);

        if (team.LeaderId == userId)
        {
            var successorId = await db.Developers
                .Where(member => member.TeamId == teamId && member.Id != userId)
                .OrderBy(member => member.Name)
                .ThenBy(member => member.Id)
                .Select(member => (Guid?)member.Id)
                .FirstOrDefaultAsync(ct);

            if (successorId is null)
            {
                await DeleteTeamProjectAsync(team.Id, team.ProjectId, ct);
                await tx.CommitAsync(ct);
                return true;
            }

            team.LeaderId = successorId.Value;
        }

        if (developer.TeamId == teamId)
            developer.TeamId = null;

        var reservations = await db.Reservations
            .Include(reservation => reservation.Ticket)
            .Where(reservation => reservation.AssigneeId == userId
                && reservation.EndedAt == null
                && reservation.Ticket.ProjectId == team.ProjectId)
            .ToListAsync(ct);

        var endedAt = DateTime.UtcNow;
        foreach (var reservation in reservations)
        {
            reservation.EndedAt = endedAt;
            if (reservation.Ticket.Status == TicketStatus.Reserved)
                reservation.Ticket.Status = TicketStatus.Open;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private async Task DeleteTeamProjectAsync(Guid teamId, Guid projectId, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Projects" WHERE "Id" = {projectId} FOR UPDATE""", ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "ProjectId" = {projectId} ORDER BY "Id" FOR UPDATE""",
            ct);

        await db.Notifications
            .Where(item => item.Ticket != null && item.Ticket.ProjectId == projectId)
            .ExecuteDeleteAsync(ct);
        await db.DeadlineChangeRequests
            .Where(item => item.Ticket.ProjectId == projectId)
            .ExecuteDeleteAsync(ct);
        await db.Reservations
            .Where(item => item.Ticket.ProjectId == projectId)
            .ExecuteDeleteAsync(ct);
        await db.FixSubmissions
            .Where(item => item.Ticket.ProjectId == projectId)
            .ExecuteDeleteAsync(ct);

        await db.Chats.Where(chat => chat.TeamId == teamId).ExecuteDeleteAsync(ct);
        await db.Teams.Where(team => team.Id == teamId).ExecuteDeleteAsync(ct);
        await db.Projects.Where(project => project.Id == projectId).ExecuteDeleteAsync(ct);
    }

    public async Task<TransferLeadershipStatus> TransferLeadershipAsync(
        Guid teamId, Guid currentLeaderId, Guid newLeaderId, CancellationToken ct)
    {
        if (currentLeaderId == newLeaderId)
            return TransferLeadershipStatus.SameLeader;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (!await db.Teams.AnyAsync(t => t.Id == teamId && t.LeaderId == currentLeaderId, ct))
            return TransferLeadershipStatus.Forbidden;

        await TeamMembershipLocks.LockTeamAsync(db, teamId, ct);
        await TeamMembershipLocks.LockUserAsync(db, currentLeaderId, ct);
        await TeamMembershipLocks.LockUserAsync(db, newLeaderId, ct);

        var team = await db.Teams.SingleOrDefaultAsync(t => t.Id == teamId, ct);
        var oldLeader = await db.Developers.SingleOrDefaultAsync(d => d.Id == currentLeaderId, ct);
        var newLeader = await db.Developers.SingleOrDefaultAsync(d => d.Id == newLeaderId, ct);

        if (team is null || oldLeader is null || team.LeaderId != currentLeaderId)
            return TransferLeadershipStatus.Forbidden;

        if (newLeader is null || newLeader.TeamId != teamId)
            return TransferLeadershipStatus.MemberNotFound;

        team.LeaderId = newLeader.Id;
        newLeader.TeamId = null;
        oldLeader.TeamId = team.Id;

        db.Notifications.Add(NotificationService.Create(
            newLeader.Id,
            NotificationType.Team,
            $"Капитан {oldLeader.Name} передал вам лидерство в команде."));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return TransferLeadershipStatus.Transferred;
    }

    public async Task<bool> DismissTeamAsync(Guid teamId, Guid leaderId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (!await db.Teams.AnyAsync(t => t.Id == teamId && t.LeaderId == leaderId, ct))
            return false;

        await TeamMembershipLocks.LockTeamAsync(db, teamId, ct);

        var team = await db.Teams.SingleOrDefaultAsync(t => t.Id == teamId, ct);
        if (team is null || team.LeaderId != leaderId)
            return false;

        var memberIds = await db.Developers
            .Where(d => d.TeamId == teamId && d.Id != leaderId)
            .Select(d => d.Id)
            .ToListAsync(ct);

        await db.Notifications
            .Where(n => n.Type == NotificationType.ChatMessage
                && (n.RecipientId == leaderId || memberIds.Contains(n.RecipientId)))
            .ExecuteDeleteAsync(ct);

        foreach (var memberId in memberIds)
        {
            db.Notifications.Add(NotificationService.Create(
                memberId,
                NotificationType.Team,
                "Команда и проект были распущены капитаном."));
        }

        await db.SaveChangesAsync(ct);

        await db.Developers
            .Where(d => d.TeamId == teamId)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.TeamId, (Guid?)null), ct);

        await DeleteTeamProjectAsync(team.Id, team.ProjectId, ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
