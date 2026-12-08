using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum DeveloperTicketReservationResult
{
    Updated,
    NotFound,
    Forbidden,
    Unavailable
}

public sealed class DeveloperTicketService(ApplicationDbContext db)
{
    public Task<TicketDetails?> GetAsync(Guid ticketId, Guid developerId, CancellationToken ct) =>
        TicketDetailsQuery.GetAsync(VisibleTickets(developerId), ticketId, developerId, ct);

    public Task<DeveloperTicketReservationResult> ReserveAsync(
        Guid ticketId, Guid developerId, CancellationToken ct) =>
        ChangeReservationAsync(ticketId, developerId, reserve: true, ct);

    public Task<DeveloperTicketReservationResult> ReleaseAsync(
        Guid ticketId, Guid developerId, CancellationToken ct) =>
        ChangeReservationAsync(ticketId, developerId, reserve: false, ct);

    private async Task<DeveloperTicketReservationResult> ChangeReservationAsync(
        Guid ticketId, Guid developerId, bool reserve, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var teamId = await VisibleTickets(developerId)
            .Where(ticket => ticket.Id == ticketId)
            .Select(ticket => (Guid?)ticket.Project.Team.Id)
            .SingleOrDefaultAsync(ct);

        if (teamId is null) return DeveloperTicketReservationResult.NotFound;
        await TeamMembershipLocks.LockTeamAsync(db, teamId.Value, ct);

        var ticket = await VisibleTickets(developerId)
            .SingleOrDefaultAsync(item => item.Id == ticketId && item.Project.Team.Id == teamId, ct);
        if (ticket is null) return DeveloperTicketReservationResult.NotFound;

        var reservation = await db.Reservations.SingleOrDefaultAsync(
            item => item.TicketId == ticketId && item.EndedAt == null, ct);

        if (reserve)
        {
            if (reservation?.AssigneeId == developerId) return DeveloperTicketReservationResult.Updated;
            if (reservation is not null || ticket.Status != TicketStatus.Open)
                return DeveloperTicketReservationResult.Unavailable;

            db.Reservations.Add(new Reservation
            {
                TicketId = ticketId,
                AssigneeId = developerId,
                AssignedById = developerId
            });
            ticket.Status = TicketStatus.Reserved;
        }
        else
        {
            if (reservation is null && ticket.Status == TicketStatus.Open)
                return DeveloperTicketReservationResult.Updated;
            if (reservation is not null && reservation.AssigneeId != developerId)
                return DeveloperTicketReservationResult.Forbidden;
            if (reservation is null || ticket.Status != TicketStatus.Reserved)
                return DeveloperTicketReservationResult.Unavailable;

            reservation.EndedAt = DateTime.UtcNow;
            ticket.Status = TicketStatus.Open;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return DeveloperTicketReservationResult.Updated;
    }

    public Task<TicketAttachmentFile?> GetFileAsync(
        Guid ticketId, Guid attachmentId, Guid developerId, CancellationToken ct) =>
        TicketDetailsQuery.GetFileAsync(VisibleTickets(developerId), ticketId, attachmentId, ct);

    private IQueryable<Ticket> VisibleTickets(Guid developerId) => db.Tickets.Where(ticket =>
        ticket.Project.Team.LeaderId == developerId
        || ticket.Project.Team.Members.Any(member => member.Id == developerId));
}
