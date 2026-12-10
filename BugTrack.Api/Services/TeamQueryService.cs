using System.Data;
using BugTrack.Api.Data;
using BugTrack.Api.DTOs.Teams;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed class TeamQueryService(ApplicationDbContext db)
{
    private sealed record TeamScope(Guid Id, Guid ProjectId, Guid LeaderId, string? InviteCode);

    public Task<bool> HasTeamAsync(Guid userId, CancellationToken ct) =>
        TeamsOf(userId).AnyAsync(ct);

    public async Task<TeamOverviewResponse?> GetOverviewAsync(
        Guid userId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, ct);

        var team = await FindTeamAsync(userId, ct);
        if (team is null) return null;

        var members = MembersOf(team)
            .OrderByDescending(member => member.Id == userId)
            .ThenBy(member => member.Name)
            .ThenBy(member => member.Id);

        var rows = await ProjectMembers(members, team, userId, 3).ToListAsync(ct);
        await tx.CommitAsync(ct);

        return new TeamOverviewResponse(
            team.Id,
            rows.SingleOrDefault(member => member.IsCaptain),
            rows.Where(member => !member.IsCaptain).ToList(),
            team.InviteCode);
    }

    public async Task<(bool HasTeam, TeamMemberResponse? Member)> GetMemberAsync(
        Guid userId, Guid memberId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, ct);

        var team = await FindTeamAsync(userId, ct);
        if (team is null) return (false, null);

        var members = MembersOf(team).Where(member => member.Id == memberId);
        var member = await ProjectMembers(members, team, userId, int.MaxValue)
            .SingleOrDefaultAsync(ct);

        await tx.CommitAsync(ct);
        return (true, member);
    }

    private IQueryable<Team> TeamsOf(Guid userId) =>
        db.Teams.AsNoTracking().Where(team =>
            team.LeaderId == userId || team.Members.Any(member => member.Id == userId));

    private Task<TeamScope?> FindTeamAsync(Guid userId, CancellationToken ct) =>
        TeamsOf(userId)
            .OrderByDescending(team => team.LeaderId == userId)
            .ThenBy(team => team.Id)
            .Select(team => new TeamScope(
                team.Id, team.ProjectId, team.LeaderId, team.LeaderId == userId ? team.InviteCode : null))
            .FirstOrDefaultAsync(ct);

    private IQueryable<Developer> MembersOf(TeamScope team) =>
        db.Developers.AsNoTracking().Where(member =>
            member.TeamId == team.Id || member.Id == team.LeaderId);

    private IQueryable<TeamMemberResponse> ProjectMembers(
        IQueryable<Developer> members, TeamScope team, Guid userId, int ticketLimit)
    {
        var activeReservations = db.Reservations.Where(reservation =>
            reservation.EndedAt == null
            && reservation.Ticket.ProjectId == team.ProjectId
            && reservation.Ticket.Status != TicketStatus.Closed);

        return members.Select(member => new TeamMemberResponse(
            member.Id,
            member.Name,
            member.Id == userId,
            member.Id == team.LeaderId,
            activeReservations
                .Where(reservation => reservation.AssigneeId == member.Id)
                .OrderBy(reservation => reservation.Ticket.Deadline)
                .ThenBy(reservation => reservation.TicketId)
                .Take(ticketLimit)
                .Select(reservation => new TeamTicketResponse(
                    reservation.TicketId,
                    reservation.Ticket.Name,
                    reservation.Ticket.Description))
                .ToList()));
    }
}
