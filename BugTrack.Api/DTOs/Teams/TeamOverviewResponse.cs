namespace BugTrack.Api.DTOs.Teams;

public sealed record TeamOverviewResponse(
    Guid TeamId,
    TeamMemberResponse? Captain,
    IReadOnlyList<TeamMemberResponse> Members);

public sealed record TeamMemberResponse(
    Guid Id,
    string Name,
    bool IsSelf,
    bool IsCaptain,
    IReadOnlyList<TeamTicketResponse> ReservedTickets);

public sealed record TeamTicketResponse(Guid Id, string Name, string Description);