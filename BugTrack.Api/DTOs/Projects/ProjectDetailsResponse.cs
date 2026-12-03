namespace BugTrack.Api.DTOs.Projects;

public sealed record ProjectDetailsResponse(
    string Name,
    string Description,
    bool ReservedByMe,
    bool CanReserve,
    string? RepositoryUrl,
    string? CaptainName,
    IReadOnlyList<ProjectMemberResponse> Members,
    IReadOnlyList<ProjectTicketPreview> Tickets);

public sealed record ProjectMemberResponse(string Name);

public sealed record ProjectTicketPreview(
    string Name, string Description, string? AssigneeName, string? StatusText);