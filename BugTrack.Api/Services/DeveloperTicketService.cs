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
    Unavailable,
    InvalidAssignee
}

public sealed class DeveloperTicketService(ApplicationDbContext db)
{
    public Task<TicketDetails?> GetAsync(Guid ticketId, Guid developerId, CancellationToken ct) =>
        TicketDetailsQuery.GetAsync(db, VisibleTickets(developerId), ticketId, developerId, ct);

    public Task<DeveloperTicketReservationResult> ReserveAsync(
        Guid ticketId, Guid developerId, Guid? assigneeId, CancellationToken ct) =>
        ChangeReservationAsync(ticketId, developerId, assigneeId, reserve: true, ct);

    public Task<DeveloperTicketReservationResult> ReleaseAsync(
        Guid ticketId, Guid developerId, CancellationToken ct) =>
        ChangeReservationAsync(ticketId, developerId, null, reserve: false, ct);
    private async Task<DeveloperTicketReservationResult> ChangeReservationAsync(
        Guid ticketId, Guid callerId, Guid? requestedAssigneeId, bool reserve, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);

        var ticket = await VisibleTickets(callerId)
            .Include(t => t.Project)
                .ThenInclude(p => p.Team)
            .SingleOrDefaultAsync(item => item.Id == ticketId, ct);

        if (ticket is null) return DeveloperTicketReservationResult.NotFound;

        var team = ticket.Project.Team;
        var isLeader = team.LeaderId == callerId;

        var reservation = await db.Reservations.SingleOrDefaultAsync(
            item => item.TicketId == ticketId && item.EndedAt == null, ct);

        if (reserve)
        {
            var targetAssigneeId = requestedAssigneeId ?? callerId;
            if (targetAssigneeId != callerId)
            {
                if (!isLeader)
                    return DeveloperTicketReservationResult.Forbidden;

                var inTeam = targetAssigneeId == team.LeaderId
                    || await db.Developers.AnyAsync(d => d.Id == targetAssigneeId && d.TeamId == team.Id, ct);
                if (!inTeam)
                    return DeveloperTicketReservationResult.InvalidAssignee;
            }

            if (reservation?.AssigneeId == targetAssigneeId)
                return DeveloperTicketReservationResult.Updated;
            if (reservation is not null || ticket.Status != TicketStatus.Open)
                return DeveloperTicketReservationResult.Unavailable;

            db.Reservations.Add(new Reservation
            {
                TicketId = ticketId,
                AssigneeId = targetAssigneeId,
                AssignedById = callerId
            });
            ticket.Status = TicketStatus.Reserved;

            if (targetAssigneeId != callerId)
            {
                db.Notifications.Add(NotificationService.Create(
                    targetAssigneeId,
                    NotificationType.Team,
                    $"Капитан назначил вам тикет «{ticket.Name}».",
                    ticket.Id));
            }
        }
        else
        {
            if (reservation is null && ticket.Status == TicketStatus.Open)
                return DeveloperTicketReservationResult.Updated;
            if (reservation is not null && reservation.AssigneeId != callerId && !isLeader)
                return DeveloperTicketReservationResult.Forbidden;
            if (reservation is null || ticket.Status != TicketStatus.Reserved)
                return DeveloperTicketReservationResult.Unavailable;

            reservation.EndedAt = DateTime.UtcNow;
            ticket.Status = TicketStatus.Open;

            if (reservation.AssigneeId != callerId)
            {
                db.Notifications.Add(NotificationService.Create(
                    reservation.AssigneeId,
                    NotificationType.Team,
                    $"Капитан снял с вас бронь тикета «{ticket.Name}».",
                    ticket.Id));
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return DeveloperTicketReservationResult.Updated;
    }

    public Task<TicketAttachmentFile?> GetFileAsync(
        Guid ticketId, Guid attachmentId, Guid developerId, CancellationToken ct) =>
        TicketDetailsQuery.GetFileAsync(VisibleTickets(developerId), ticketId, attachmentId, ct);

    public Task<TicketAttachmentFile?> GetFixFileAsync(
        Guid ticketId, Guid attachmentId, Guid developerId, CancellationToken ct) =>
        TicketDetailsQuery.GetFixFileAsync(VisibleTickets(developerId), ticketId, attachmentId, ct);

    private IQueryable<Ticket> VisibleTickets(Guid developerId) => db.Tickets.Where(ticket =>
        ticket.Project.Team.LeaderId == developerId
        || ticket.Project.Team.Members.Any(member => member.Id == developerId));
}