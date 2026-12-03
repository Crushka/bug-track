namespace BugTrack.Api.DTOs.Projects;

public sealed record ProjectListItem(
    Guid Id, string Name, string Description, int DeveloperCount);

public sealed record ProjectListResponse(IReadOnlyList<ProjectListItem> Items);