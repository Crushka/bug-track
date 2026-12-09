namespace BugTrack.Api.DTOs.Admin;

public sealed record AdminDashboardResponse(
    string AdminName,
    IReadOnlyList<AdminUserListItem> Users,
    IReadOnlyList<AdminUserListItem> Testers,
    IReadOnlyList<AdminProjectListItem> Projects);

public sealed record AdminUserListItem(
    Guid Id,
    string Name,
    string Login,
    string Role,
    Guid? ProjectId,
    string? ProjectName);

public sealed record AdminProjectListItem(
    Guid Id,
    string Name,
    string Description,
    int DeveloperCount);