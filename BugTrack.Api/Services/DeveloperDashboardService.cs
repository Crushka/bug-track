using BugTrack.Api.Data;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record DashboardTicket(Guid Id, string Name, string Description);

public sealed record DeveloperDashboard(
    string ProjectName,
    int DeveloperCount,
    IReadOnlyList<DashboardTicket> ReservedTickets,
    IReadOnlyList<DashboardTicket> FreeTickets);

public sealed class DeveloperDashboardService(ApplicationDbContext db)
{
    public async Task<DeveloperDashboard?> GetAsync(
        Guid teamId, Guid userId, CancellationToken ct)
    {
        var team = await db.Teams
            .Where(t => t.Id == teamId)
            .Select(t => new
            {
                t.ProjectId,
                ProjectName = t.Project.Name,
                DeveloperCount = 1 + t.Members.Count(member => member.Id != t.LeaderId)
            })
            .SingleOrDefaultAsync(ct);

        if (team is null) return null;

        var tickets = db.Tickets.Where(ticket => ticket.ProjectId == team.ProjectId);

        var reserved = await tickets
            .Where(ticket => ticket.Status != TicketStatus.Closed
                && ticket.Reservation != null
                && ticket.Reservation.EndedAt == null
                && ticket.Reservation.AssigneeId == userId)
            .OrderBy(ticket => ticket.Deadline)
            .ThenBy(ticket => ticket.Id)
            .Select(ticket => new DashboardTicket(ticket.Id, ticket.Name, ticket.Description))
            .ToListAsync(ct);

        var free = await tickets
            .Where(ticket => ticket.Status == TicketStatus.Open
                && (ticket.Reservation == null || ticket.Reservation.EndedAt != null))
            .OrderBy(ticket => ticket.Deadline)
            .ThenBy(ticket => ticket.Id)
            .Select(ticket => new DashboardTicket(ticket.Id, ticket.Name, ticket.Description))
            .ToListAsync(ct);

        return new DeveloperDashboard(team.ProjectName, team.DeveloperCount, reserved, free);
    }
}