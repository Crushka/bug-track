using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

public sealed record CreateProjectRequest(
    string? Name,
    string? Description,
    string? RepositoryUrl,
    string? InviteCode);

public sealed record JoinProjectRequest(string? InviteCode);

[Authorize]
[ApiController]
[Route("api/projects")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProjectsController(ProjectService projectService) : ControllerBase
{
    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    [HttpPost]
    [Consumes("application/json")]
    public async Task<IActionResult> Create(
        [FromBody] CreateProjectRequest request, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();

        var result = await projectService.CreateAsync(
            UserId,
            request.Name,
            request.Description,
            request.RepositoryUrl,
            request.InviteCode,
            ct);

        return result.Status switch
        {
            CreateProjectStatus.Created =>
                Ok(new { projectId = result.ProjectId, teamId = result.TeamId }),
            CreateProjectStatus.InvalidInput =>
                BadRequest(new { message = "Заполните название, описание, корректную ссылку на репозиторий и код приглашения." }),
            CreateProjectStatus.AlreadyInTeam =>
                Conflict(new { message = "Вы уже состоите в команде." }),
            CreateProjectStatus.InviteCodeTaken =>
                Conflict(new { message = "Этот код приглашения уже занят." }),
            _ => Forbid()
        };
    }

    [HttpPost("join")]
    [Consumes("application/json")]
    public async Task<IActionResult> Join(
        [FromBody] JoinProjectRequest request, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();

        var result = await projectService.JoinAsync(UserId, request.InviteCode, ct);

        return result.Status switch
        {
            JoinProjectStatus.Joined =>
                Ok(new { projectId = result.ProjectId }),
            JoinProjectStatus.NotFound =>
                NotFound(new { message = "Команда с таким кодом приглашения не найдена." }),
            JoinProjectStatus.AlreadyInTeam =>
                Conflict(new { message = "Вы уже состоите в команде." }),
            _ => Forbid()
        };
    }
}