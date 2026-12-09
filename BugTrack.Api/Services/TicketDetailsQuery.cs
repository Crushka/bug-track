using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record TicketAttachmentDetails(Guid Id, string FileName, bool CanPreview);

public sealed record TicketFixReviewDetails(
    Guid Id, string Decision, string Reason, DateTime? ReviewedAt, string ReviewerName);

public sealed record TicketFixSubmissionDetails(
    Guid Id,
    string CommitUrl,
    string Description,
    DateTime SubmittedAt,
    Guid DeveloperId,
    string DeveloperName,
    IReadOnlyList<TicketAttachmentDetails> Attachments,
    TicketFixReviewDetails? LeadReview,
    TicketFixReviewDetails? QaReview);

public sealed record TicketDeadlineProposalDetails(
    Guid Id,
    DateTime PreviousDeadline,
    DateTime NewDeadline,
    string Reason,
    DateTime CreatedAt);

public sealed record TicketDetails(
    string Name,
    string Description,
    int Priority,
    DateOnly Deadline,
    IReadOnlyList<string> ReproSteps,
    IReadOnlyList<TicketAttachmentDetails> Attachments,
    string? AssigneeName,
    bool ReservedByMe,
    bool CanReserve,
    bool CanRelease,
    string Status,
    IReadOnlyList<TicketFixSubmissionDetails> FixSubmissions,
    int RemainingDeadlineAppeals,
    TicketDeadlineProposalDetails? PendingDeadlineProposal);

public sealed record TicketAttachmentFile(string FileName, string MimeType, byte[] Content);

internal static class TicketDetailsQuery
{
    public static async Task<TicketDetails?> GetAsync(
        ApplicationDbContext db,
        IQueryable<Ticket> tickets,
        Guid ticketId,
        Guid? developerId,
        CancellationToken ct)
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
                    .ToList(),
                FixSubmissions = item.FixSubmissions
                    .OrderByDescending(fs => fs.SubmittedAt)
                    .ThenByDescending(fs => fs.Id)
                    .Select(fs => new
                    {
                        fs.Id,
                        fs.CommitUrl,
                        fs.Description,
                        fs.SubmittedAt,
                        fs.DeveloperId,
                        DeveloperName = fs.Developer.Name,
                        Attachments = fs.Attachments
                            .Where(a => a.Content != null)
                            .OrderBy(a => a.FileName).ThenBy(a => a.Id)
                            .Select(a => new { a.Id, a.FileName, a.MimeType })
                            .ToList(),
                        LeadReview = fs.Reviews.OfType<LeadReview>()
                            .Select(lr => new TicketFixReviewDetails(
                                lr.Id, lr.Decision.ToString(), lr.Reason, lr.ReviewedAt, lr.Reviewer.Name))
                            .FirstOrDefault(),
                        QaReview = fs.Reviews.OfType<QAReview>()
                            .Select(qr => new TicketFixReviewDetails(
                                qr.Id, qr.Decision.ToString(), qr.Reason, qr.ReviewedAt, qr.Reviewer.Name))
                            .FirstOrDefault()
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(ct);

        if (ticket is null) return null;

        var deadlineProposal = await db.DeadlineChangeRequests
            .AsNoTracking()
            .Where(d => d.TicketId == ticketId)
            .OrderByDescending(d => d.Status == RequestStatus.Pending)
            .ThenByDescending(d => d.CreatedAt)
            .Select(d => new
            {
                IsPending = d.Status == RequestStatus.Pending,
                Details = new TicketDeadlineProposalDetails(
                    d.Id, d.PreviousDeadline, d.NewDeadline, d.Reason, d.CreatedAt)
            })
            .FirstOrDefaultAsync(ct);

        var reservedByMe = developerId.HasValue && ticket.Reservation?.AssigneeId == developerId;
        var fixSubmissions = ticket.FixSubmissions.Select(fs => new TicketFixSubmissionDetails(
            fs.Id,
            fs.CommitUrl,
            fs.Description,
            fs.SubmittedAt,
            fs.DeveloperId,
            fs.DeveloperName,
            fs.Attachments.Select(a => new TicketAttachmentDetails(
                a.Id, a.FileName, IsPreviewable(a.MimeType))).ToArray(),
            fs.LeadReview,
            fs.QaReview)).ToArray();

        return new TicketDetails(
            ticket.Name,
            ticket.Description,
            (int)ticket.Priority + 1,
            DateOnly.FromDateTime(ticket.Deadline),
            ticket.ReproSteps,
            ticket.Attachments.Select(file => new TicketAttachmentDetails(
                file.Id, file.FileName, IsPreviewable(file.MimeType))).ToArray(),
            ticket.Reservation?.Name,
            reservedByMe,
            developerId.HasValue && ticket.Status == TicketStatus.Open && ticket.Reservation is null,
            reservedByMe && ticket.Status == TicketStatus.Reserved,
            ticket.Status.ToString(),
            fixSubmissions,
            deadlineProposal is null ? 1 : 0,
            deadlineProposal?.IsPending == true ? deadlineProposal.Details : null);
    }

    public static Task<TicketAttachmentFile?> GetFileAsync(
        IQueryable<Ticket> tickets, Guid ticketId, Guid attachmentId, CancellationToken ct) =>
        tickets.Where(ticket => ticket.Id == ticketId)
            .SelectMany(ticket => ticket.Attachments)
            .Where(file => file.Id == attachmentId && file.Content != null)
            .Select(file => new TicketAttachmentFile(file.FileName, file.MimeType, file.Content!))
            .SingleOrDefaultAsync(ct);

    public static Task<TicketAttachmentFile?> GetFixFileAsync(
        IQueryable<Ticket> tickets, Guid ticketId, Guid attachmentId, CancellationToken ct) =>
        tickets.Where(ticket => ticket.Id == ticketId)
            .SelectMany(ticket => ticket.FixSubmissions)
            .SelectMany(fs => fs.Attachments)
            .Where(file => file.Id == attachmentId && file.Content != null)
            .Select(file => new TicketAttachmentFile(file.FileName, file.MimeType, file.Content!))
            .SingleOrDefaultAsync(ct);

    public static bool IsPreviewable(string mimeType) =>
        mimeType.ToLowerInvariant() is "image/png" or "image/jpeg" or "image/gif"
            or "image/webp" or "image/avif" or "image/bmp";
}
