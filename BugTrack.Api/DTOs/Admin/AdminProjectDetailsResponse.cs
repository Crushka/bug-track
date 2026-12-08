namespace BugTrack.Api.DTOs.Admin;

public sealed record AdminProjectDetailsResponse(
    Guid Id,
    string Name,
    IReadOnlyList<AdminProjectMemberItem> Members);

public sealed record AdminProjectMemberItem(
    Guid Id,
    string Name,
    string Role);