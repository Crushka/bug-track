namespace BugTrack.Api.DTOs.Projects;

public sealed record DeadlineProposalItem(
    string TicketName, DateTime PreviousDeadline, DateTime NewDeadline, string Reason);

public sealed record DeadlineProposalsResponse(IReadOnlyList<DeadlineProposalItem> Items);