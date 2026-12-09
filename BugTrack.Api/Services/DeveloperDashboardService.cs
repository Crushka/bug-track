using BugTrack.Api.Data;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record DashboardTicket(Guid Id, string Name, string Description);

public sealed record DeveloperDashboard(
    string ProjectName,
    string RepositoryUrl,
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
                RepositoryUrl = t.Project.GitLink,
                DeveloperCount = 1 + t.Members.Count(member => member.Id != t.LeaderId)
            })
            .SingleOrDefaultAsync(ct);

        if (team is null) return null;

        var tickets = db.Tickets.Where(ticket => ticket.ProjectId == team.ProjectId);

        var reserved = await tickets
            .Where(ticket => ticket.Status != TicketStatus.Closed
                && ticket.Reservations.Any(r => r.EndedAt == null && r.AssigneeId == userId))
            .OrderBy(ticket => ticket.Deadline)
            .ThenBy(ticket => ticket.Id)
            .Select(ticket => new DashboardTicket(ticket.Id, ticket.Name, ticket.Description))
            .ToListAsync(ct);

        var free = await tickets
            .Where(ticket => ticket.Status == TicketStatus.Open
                && !ticket.Reservations.Any(r=> r.EndedAt == null))
            .OrderBy(ticket => ticket.Deadline)
            .ThenBy(ticket => ticket.Id)
            .Select(ticket => new DashboardTicket(ticket.Id, ticket.Name, ticket.Description))
            .ToListAsync(ct);

        return new DeveloperDashboard(team.ProjectName, team.RepositoryUrl, team.DeveloperCount, reserved, free);
    }
}
