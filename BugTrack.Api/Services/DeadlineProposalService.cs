using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum CreateDeadlineProposalStatus
{
    Created,
    NotFound,
    Forbidden,
    InvalidInput,
    InvalidDeadline,
    TicketClosed,
    NoAssignedTester,
    AttemptAlreadyUsed
}

public sealed record CreateDeadlineProposalResult(
    CreateDeadlineProposalStatus Status,
    Guid ProposalId = default);

public enum DeadlineProposalDecisionAction
{
    Accept,
    Reject,
    CustomDeadline
}

public enum DecideDeadlineProposalStatus
{
    Decided,
    NotFound,
    Forbidden,
    AlreadyDecided,
    InvalidDeadline
}

public sealed class DeadlineProposalService(ApplicationDbContext db)
{
    public async Task<CreateDeadlineProposalResult> CreateAsync(
        Guid ticketId,
        Guid leaderId,
        DateTime? newDeadline,
        string? reason,
        CancellationToken ct)
    {
        var trimmedReason = reason?.Trim() ?? "";
        if (trimmedReason.Length is 0 or > 1000)
            return new(CreateDeadlineProposalStatus.InvalidInput);

        if (newDeadline is not DateTime rawDeadline)
            return new(CreateDeadlineProposalStatus.InvalidDeadline);

        var utcDeadline = NormalizeToUtc(rawDeadline);
        if (DateOnly.FromDateTime(utcDeadline) < DateOnly.FromDateTime(DateTime.UtcNow))
            return new(CreateDeadlineProposalStatus.InvalidDeadline);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);

        var ticket = await db.Tickets
            .Include(t => t.Project)
                .ThenInclude(p => p.Team)
            .SingleOrDefaultAsync(t => t.Id == ticketId, ct);

        if (ticket is null)
            return new(CreateDeadlineProposalStatus.NotFound);

        var team = ticket.Project.Team;
        if (team is null || team.LeaderId != leaderId)
            return new(CreateDeadlineProposalStatus.Forbidden);

        if (ticket.Status == TicketStatus.Closed)
            return new(CreateDeadlineProposalStatus.TicketClosed);

        if (ticket.Project.TesterId is not Guid testerId)
            return new(CreateDeadlineProposalStatus.NoAssignedTester);

        var hasPreviousProposal = await db.DeadlineChangeRequests
            .AnyAsync(d => d.TicketId == ticketId, ct);

        if (hasPreviousProposal)
            return new(CreateDeadlineProposalStatus.AttemptAlreadyUsed);

        var proposal = new DeadlineChangeRequest
        {
            TicketId = ticket.Id,
            RequestedById = leaderId,
            ReviewerId = testerId,
            PreviousDeadline = ticket.Deadline,
            NewDeadline = utcDeadline,
            Reason = trimmedReason
        };

        db.DeadlineChangeRequests.Add(proposal);

        db.Notifications.Add(NotificationService.Create(
            testerId,
            NotificationType.NewDeadline,
            $"Запрос на перенос дедлайна по тикету «{ticket.Name}» до {utcDeadline:dd.MM.yyyy}.",
            ticket.Id));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(CreateDeadlineProposalStatus.Created, proposal.Id);
    }

    public async Task<DecideDeadlineProposalStatus> DecideAsync(
        Guid projectId,
        Guid proposalId,
        Guid qaId,
        DeadlineProposalDecisionAction action,
        DateTime? customDeadline,
        CancellationToken ct)
    {
        if (!await db.QAs.AnyAsync(q => q.Id == qaId, ct))
            return DecideDeadlineProposalStatus.Forbidden;

        DateTime? normalizedCustom = null;
        if (action == DeadlineProposalDecisionAction.CustomDeadline)
        {
            if (customDeadline is not DateTime raw)
                return DecideDeadlineProposalStatus.InvalidDeadline;

            normalizedCustom = NormalizeToUtc(raw);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT 1 FROM "DeadlineChangeRequests" WHERE "Id" = {proposalId} FOR UPDATE""", ct);

        var proposal = await db.DeadlineChangeRequests
            .Include(d => d.Ticket)
                .ThenInclude(t => t.Project)
                    .ThenInclude(p => p.Team)
            .Include(d => d.Ticket)
                .ThenInclude(t => t.Reservations.Where(r => r.EndedAt == null))
            .SingleOrDefaultAsync(d => d.Id == proposalId && d.Ticket.ProjectId == projectId, ct);

        if (proposal is null)
            return DecideDeadlineProposalStatus.NotFound;

        if (proposal.ReviewerId != qaId || proposal.Ticket.Project.TesterId != qaId)
            return DecideDeadlineProposalStatus.Forbidden;

        if (proposal.Status != RequestStatus.Pending)
            return DecideDeadlineProposalStatus.AlreadyDecided;

        if (normalizedCustom is DateTime replacement
            && DateOnly.FromDateTime(replacement) < DateOnly.FromDateTime(proposal.PreviousDeadline))
            return DecideDeadlineProposalStatus.InvalidDeadline;

        proposal.DecidedAt = DateTime.UtcNow;

        var recipients = new HashSet<Guid> { proposal.RequestedById };
        var activeAssigneeId = proposal.Ticket.Reservations.FirstOrDefault()?.AssigneeId;
        if (activeAssigneeId.HasValue)
            recipients.Add(activeAssigneeId.Value);

        switch (action)
        {
            case DeadlineProposalDecisionAction.Accept:
                proposal.Status = RequestStatus.Accepted;
                proposal.Ticket.Deadline = proposal.NewDeadline;
                AddNotifications(
                    recipients,
                    NotificationType.NewDeadline,
                    $"Тестировщик одобрил перенос дедлайна по тикету «{proposal.Ticket.Name}» на {proposal.NewDeadline:dd.MM.yyyy}.",
                    proposal.TicketId);
                break;

            case DeadlineProposalDecisionAction.Reject:
                proposal.Status = RequestStatus.Rejected;
                db.Notifications.Add(NotificationService.Create(
                    proposal.Ticket.Project.Team.LeaderId,
                    NotificationType.Rejected,
                    "Предложение по дедлайну отклонено",
                    proposal.TicketId));
                break;

            case DeadlineProposalDecisionAction.CustomDeadline:
                proposal.Status = RequestStatus.Rejected;
                proposal.Ticket.Deadline = normalizedCustom!.Value;
                AddNotifications(
                    recipients,
                    NotificationType.NewDeadline,
                    $"Тестировщик установил новый дедлайн по тикету «{proposal.Ticket.Name}»: {normalizedCustom.Value:dd.MM.yyyy}.",
                    proposal.TicketId);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return DecideDeadlineProposalStatus.Decided;
    }

    private void AddNotifications(
        IEnumerable<Guid> recipientIds, NotificationType type, string description, Guid ticketId)
    {
        foreach (var recipientId in recipientIds)
            db.Notifications.Add(NotificationService.Create(recipientId, type, description, ticketId));
    }

    private static DateTime NormalizeToUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };
}
