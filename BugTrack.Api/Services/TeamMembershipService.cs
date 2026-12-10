using BugTrack.Api.Data;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using BugTrack.Api.Entities;

namespace BugTrack.Api.Services;

public enum ProjectMemberRemovalResult
{
    Removed,
    TeamNotFound,
    MemberNotFound
}

public enum TransferLeadershipStatus { Transferred, Forbidden, MemberNotFound, SameLeader }

public sealed class TeamMembershipService(ApplicationDbContext db)
{
    public async Task<bool> LeaveAsync(Guid teamId, Guid userId, CancellationToken ct)
    {
        var teams = db.Teams.Where(team => team.Id == teamId);
        var result = await RemoveMemberAsync(teams, userId, orderSuccessorsById: false, ct);

        return result == ProjectMemberRemovalResult.Removed;
    }

    public Task<ProjectMemberRemovalResult> RemoveFromProjectAsync(
        Guid projectId, Guid userId, CancellationToken ct)
    {
        var teams = db.Teams.Where(team => team.ProjectId == projectId);

        return RemoveMemberAsync(teams, userId, orderSuccessorsById: true, ct);
    }

    private async Task<ProjectMemberRemovalResult> RemoveMemberAsync(
        IQueryable<Team> teams,
        Guid userId,
        bool orderSuccessorsById,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var target = await teams
            .Select(team => new
            {
                team.Id,
                HasMember = team.LeaderId == userId
                    || team.Members.Any(member => member.Id == userId)
            })
            .SingleOrDefaultAsync(ct);

        if (target is null)
            return ProjectMemberRemovalResult.TeamNotFound;

        if (!target.HasMember)
            return ProjectMemberRemovalResult.MemberNotFound;

        await TeamMembershipLocks.LockTeamAsync(db, target.Id, ct);
        await TeamMembershipLocks.LockUserAsync(db, userId, ct);

        var team = await teams.SingleOrDefaultAsync(candidate => candidate.Id == target.Id, ct);

        if (team is null)
            return ProjectMemberRemovalResult.TeamNotFound;

        var developer = await db.Developers
            .SingleOrDefaultAsync(member => member.Id == userId, ct);

        if (developer is null || (team.LeaderId != userId && developer.TeamId != team.Id))
            return ProjectMemberRemovalResult.MemberNotFound;

        await RemoveDeveloperFromTeamAsync(team, developer, orderSuccessorsById, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ProjectMemberRemovalResult.Removed;
    }

    internal async Task RemoveDeveloperFromTeamAsync(
        Team team,
        Developer developer,
        bool orderSuccessorsById,
        CancellationToken ct)
    {
        await db.Notifications
            .Where(n => n.Type == NotificationType.ChatMessage && n.RecipientId == developer.Id)
            .ExecuteDeleteAsync(ct);

        if (team.LeaderId == developer.Id)
        {
            var candidates = db.Developers.Where(member =>
                member.TeamId == team.Id
                && member.Id != developer.Id
                && member.DeactivatedAt == null);

            var orderedCandidates = orderSuccessorsById
                ? candidates.OrderBy(member => member.Id)
                : candidates.OrderBy(member => member.Name).ThenBy(member => member.Id);

            var successorId = await orderedCandidates
                .Select(member => (Guid?)member.Id)
                .FirstOrDefaultAsync(ct);

            if (successorId is null)
            {
                await DeleteTeamProjectAsync(team.Id, team.ProjectId, ct);
                return;
            }

            team.LeaderId = successorId.Value;
        }

        if (developer.TeamId == team.Id)
            developer.TeamId = null;

        var reservations = await db.Reservations
            .Include(reservation => reservation.Ticket)
            .Where(reservation =>
                reservation.AssigneeId == developer.Id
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
