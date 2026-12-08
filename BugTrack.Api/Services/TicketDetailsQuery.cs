using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record TicketAttachmentDetails(Guid Id, string FileName, bool CanPreview);

public sealed record TicketDetails(
    string Name, string Description, int Priority, DateOnly Deadline,
    IReadOnlyList<string> ReproSteps, IReadOnlyList<TicketAttachmentDetails> Attachments,
    string? AssigneeName, bool ReservedByMe, bool CanReserve, bool CanRelease);

public sealed record TicketAttachmentFile(string FileName, string MimeType, byte[] Content);

internal static class TicketDetailsQuery
{
    public static async Task<TicketDetails?> GetAsync(
        IQueryable<Ticket> tickets, Guid ticketId, Guid? developerId, CancellationToken ct)
    {
        var ticket = await tickets
            .AsNoTracking()
            .Where(item => item.Id == ticketId)
            .Select(item => new
            {
                item.Name,
                item.Description,
                item.Priority,
                item.Deadline,
                item.ReproSteps,
                item.Status,
                Reservation = item.Reservations
                    .Where(reservation => reservation.EndedAt == null)
                    .Select(reservation => new { reservation.AssigneeId, reservation.Assignee.Name })
                    .FirstOrDefault(),
                Attachments = item.Attachments
                    .Where(file => file.Content != null)
                    .OrderBy(file => file.FileName).ThenBy(file => file.Id)
                    .Select(file => new { file.Id, file.FileName, file.MimeType })
                    .ToList()
            })
            .SingleOrDefaultAsync(ct);

        if (ticket is null) return null;

        var reservedByMe = developerId.HasValue && ticket.Reservation?.AssigneeId == developerId;
        return new TicketDetails(
            ticket.Name, ticket.Description, (int)ticket.Priority + 1,
            DateOnly.FromDateTime(ticket.Deadline), ticket.ReproSteps,
            ticket.Attachments.Select(file => new TicketAttachmentDetails(
                file.Id, file.FileName, IsPreviewable(file.MimeType))).ToArray(),
            ticket.Reservation?.Name,
            reservedByMe,
            developerId.HasValue && ticket.Status == TicketStatus.Open && ticket.Reservation is null,
            reservedByMe && ticket.Status == TicketStatus.Reserved);
    }

    public static Task<TicketAttachmentFile?> GetFileAsync(
        IQueryable<Ticket> tickets, Guid ticketId, Guid attachmentId, CancellationToken ct) =>
        tickets.Where(ticket => ticket.Id == ticketId)
            .SelectMany(ticket => ticket.Attachments)
            .Where(file => file.Id == attachmentId && file.Content != null)
            .Select(file => new TicketAttachmentFile(file.FileName, file.MimeType, file.Content!))
            .SingleOrDefaultAsync(ct);

    public static bool IsPreviewable(string mimeType) =>
        mimeType.ToLowerInvariant() is "image/png" or "image/jpeg" or "image/gif"
            or "image/webp" or "image/avif" or "image/bmp";
}
