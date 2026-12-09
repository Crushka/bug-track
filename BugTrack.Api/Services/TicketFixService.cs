using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum SubmitFixStatus
{
    Submitted,
    NotFound,
    Forbidden,
    InvalidInput,
    InvalidState
}

public sealed record SubmitFixResult(
    SubmitFixStatus Status,
    Guid FixSubmissionId = default,
    TicketStatus? NextTicketStatus = null);

public enum ReviewFixStatus
{
    Reviewed,
    NotFound,
    Forbidden,
    InvalidInput,
    InvalidDeadline,
    InvalidState,
    Superseded,
    AlreadyReviewed
}

public sealed class TicketFixService(ApplicationDbContext db)
{
    public async Task<SubmitFixResult> SubmitFixAsync(
        Guid ticketId,
        Guid developerId,
        string? commitUrl,
        CancellationToken ct)
    {
        var trimmedUrl = commitUrl?.Trim() ?? "";

        if (trimmedUrl.Length is 0 or > 500
            || !Uri.TryCreate(trimmedUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return new(SubmitFixStatus.InvalidInput);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);

        var ticket = await db.Tickets
            .Include(t => t.Project)
                .ThenInclude(p => p.Team)
            .Include(t => t.Reservations.Where(r => r.EndedAt == null))
            .SingleOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket is null)
            return new(SubmitFixStatus.NotFound);

        var team = ticket.Project.Team;
        if (team is null)
            return new(SubmitFixStatus.Forbidden);

        var activeReservation = ticket.Reservations.SingleOrDefault();
        if (activeReservation is null || activeReservation.AssigneeId != developerId)
            return new(SubmitFixStatus.Forbidden);

        if (ticket.Status is not (TicketStatus.Reserved or TicketStatus.LeadReview or TicketStatus.QAReview))
            return new(SubmitFixStatus.InvalidState);

        var isLeader = team.LeaderId == developerId;
        var nextStatus = isLeader ? TicketStatus.QAReview : TicketStatus.LeadReview;

        var submission = new FixSubmission
        {
            TicketId = ticket.Id,
            DeveloperId = developerId,
            CommitUrl = trimmedUrl
        };

        db.FixSubmissions.Add(submission);
        ticket.Status = nextStatus;

        var reviewerId = isLeader ? ticket.Project.TesterId : team.LeaderId;
        if (reviewerId is Guid recipientId)
            db.Notifications.Add(NotificationService.CreateSolutionSubmitted(recipientId, ticket.Id));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(SubmitFixStatus.Submitted, submission.Id, nextStatus);
    }

    public async Task<ReviewFixStatus> ReviewByLeadAsync(
        Guid ticketId,
        Guid fixId,
        Guid leaderId,
        bool accepted,
        string reason,
        CancellationToken ct)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if ((!accepted && trimmedReason.Length == 0) || trimmedReason.Length > 2000)
            return ReviewFixStatus.InvalidInput;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);

        var ticket = await db.Tickets
            .Include(t => t.Project)
                .ThenInclude(p => p.Team)
            .SingleOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket is null)
            return ReviewFixStatus.NotFound;

        var team = ticket.Project.Team;
        if (team is null || team.LeaderId != leaderId)
            return ReviewFixStatus.Forbidden;

        if (ticket.Status != TicketStatus.LeadReview)
            return ReviewFixStatus.InvalidState;

        var submission = await db.FixSubmissions
            .Include(fs => fs.Reviews)
            .Where(fs => fs.TicketId == ticketId && fs.Id == fixId)
            .SingleOrDefaultAsync(ct);

        if (submission is null)
            return ReviewFixStatus.NotFound;

        if (submission.Id != await GetLatestSubmissionIdAsync(ticketId, ct))
            return ReviewFixStatus.Superseded;

        if (submission.Reviews.OfType<LeadReview>().Any())
            return ReviewFixStatus.AlreadyReviewed;

        var now = DateTime.UtcNow;
        db.LeadReviews.Add(new LeadReview
        {
            FixSubmissionId = submission.Id,
            ReviewerId = leaderId,
            Decision = accepted ? ReviewDecision.Accepted : ReviewDecision.Rejected,
            Reason = trimmedReason,
            ReviewedAt = now
        });

        if (accepted)
        {
            ticket.Status = TicketStatus.QAReview;

            db.Notifications.Add(NotificationService.Create(
                submission.DeveloperId,
                NotificationType.Accepted,
                $"Капитан принял ваш фикс по тикету «{ticket.Name}» и отправил тестировщику.",
                ticket.Id));

            if (ticket.Project.TesterId is Guid testerId)
            {
                db.Notifications.Add(NotificationService.CreateSolutionSubmitted(testerId, ticket.Id));
            }
        }
        else
        {
            ticket.Status = TicketStatus.Reserved;

            db.Notifications.Add(NotificationService.Create(
                submission.DeveloperId,
                NotificationType.Rejected,
                $"Капитан отклонил фикс по тикету «{ticket.Name}». Причина: {trimmedReason}",
                ticket.Id));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ReviewFixStatus.Reviewed;
    }

    public async Task<ReviewFixStatus> ReviewByQaAsync(
        Guid projectId,
        Guid ticketId,
        Guid fixId,
        Guid qaId,
        bool accepted,
        string reason,
        DateTime? newDeadline,
        CancellationToken ct)
    {
        if (!await db.QAs.AnyAsync(q => q.Id == qaId, ct))
            return ReviewFixStatus.Forbidden;

        var trimmedReason = reason?.Trim() ?? string.Empty;
        if ((!accepted && trimmedReason.Length == 0) || trimmedReason.Length > 2000)
            return ReviewFixStatus.InvalidInput;

        DateTime? normalizedDeadline = null;
        if (!accepted)
        {
            if (newDeadline is not DateTime rawDeadline)
                return ReviewFixStatus.InvalidDeadline;

            var utcDeadline = NormalizeToUtc(rawDeadline);
            if (DateOnly.FromDateTime(utcDeadline) < DateOnly.FromDateTime(DateTime.UtcNow))
                return ReviewFixStatus.InvalidDeadline;

            normalizedDeadline = utcDeadline;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);

        var ticket = await db.Tickets
            .Include(t => t.Project)
            .Include(t => t.Reservations.Where(r => r.EndedAt == null))
            .SingleOrDefaultAsync(t => t.Id == ticketId && t.ProjectId == projectId, ct);

        if (ticket is null)
            return ReviewFixStatus.NotFound;

        if (ticket.Project.TesterId != qaId)
            return ReviewFixStatus.Forbidden;

        if (ticket.Status != TicketStatus.QAReview)
            return ReviewFixStatus.InvalidState;

        var submission = await db.FixSubmissions
            .Include(fs => fs.Reviews)
            .Where(fs => fs.TicketId == ticketId && fs.Id == fixId)
            .SingleOrDefaultAsync(ct);

        if (submission is null)
            return ReviewFixStatus.NotFound;

        if (submission.Id != await GetLatestSubmissionIdAsync(ticketId, ct))
            return ReviewFixStatus.Superseded;

        if (submission.Reviews.OfType<QAReview>().Any())
            return ReviewFixStatus.AlreadyReviewed;

        var now = DateTime.UtcNow;
        db.QAReviews.Add(new QAReview
        {
            FixSubmissionId = submission.Id,
            ReviewerId = qaId,
            Decision = accepted ? ReviewDecision.Accepted : ReviewDecision.Rejected,
            Reason = trimmedReason,
            ReviewedAt = now
        });

        if (accepted)
        {
            ticket.Status = TicketStatus.Closed;

            var activeReservation = ticket.Reservations.SingleOrDefault();
            if (activeReservation is not null)
                activeReservation.EndedAt = now;

            db.Notifications.Add(NotificationService.Create(
                submission.DeveloperId,
                NotificationType.Accepted,
                $"Тестировщик принял фикс и закрыл тикет «{ticket.Name}».",
                ticket.Id));
        }
        else
        {
            ticket.Status = TicketStatus.Reserved;
            ticket.Deadline = normalizedDeadline!.Value;

            db.Notifications.Add(NotificationService.Create(
                submission.DeveloperId,
                NotificationType.Rejected,
                $"Тестировщик отклонил фикс по тикету «{ticket.Name}». Причина: {trimmedReason}. Новый дедлайн: {ticket.Deadline:dd.MM.yyyy}.",
                ticket.Id));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ReviewFixStatus.Reviewed;
    }

    private Task<Guid> GetLatestSubmissionIdAsync(Guid ticketId, CancellationToken ct) =>
        db.FixSubmissions
            .Where(submission => submission.TicketId == ticketId)
            .OrderByDescending(submission => submission.SubmittedAt)
            .ThenByDescending(submission => submission.Id)
            .Select(submission => submission.Id)
            .FirstAsync(ct);

    private static DateTime NormalizeToUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };
}
