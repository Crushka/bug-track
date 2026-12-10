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
public sealed record DecideDeadlineProposalRequest(string Action, DateTime? NewDeadline);

[ApiController]
[Authorize]
[Route("api/projects")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProjectsController(
    ProjectQueryService projects,
    ProjectReservationService reservations,
    ProjectService projectService,
    DeadlineProposalService deadlineProposals) : ControllerBase
{
    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    [HttpGet]
    public async Task<IActionResult> GetList([FromQuery] string? scope, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        ProjectListScope? listScope = scope switch
        {
            "testing" => ProjectListScope.Testing,
            "available" => ProjectListScope.Available,
            _ => null
        };

        if (listScope is null)
            return BadRequest(new { message = "Укажите scope=testing или scope=available." });

        var result = await projects.GetListAsync(userId, listScope.Value, ct);
        if (result is null)
            return Forbid();

        return Ok(result);
    }

    [HttpGet("{projectId:guid}")]
    public async Task<IActionResult> GetDetails(Guid projectId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = await projects.GetDetailsAsync(projectId, userId, ct);

        return result.Status switch
        {
            ProjectDetailsStatus.Found => Ok(result.Project),
            ProjectDetailsStatus.NotFound => NotFound(new { message = "Проект не найден." }),
            ProjectDetailsStatus.Forbidden => Forbid(),
            _ => throw new InvalidOperationException("Неизвестный результат загрузки проекта.")
        };
    }

    [HttpGet("{projectId:guid}/deadline-proposals")]
    public async Task<IActionResult> GetDeadlineProposals(Guid projectId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = await projects.GetDeadlineProposalsAsync(projectId, userId, ct);

        return result.Status switch
        {
            DeadlineProposalsStatus.Found => Ok(result.Response),
            DeadlineProposalsStatus.NotFound => NotFound(new { message = "Проект не найден." }),
            DeadlineProposalsStatus.Forbidden => Forbid(),
            _ => throw new InvalidOperationException("Неизвестный результат загрузки предложений.")
        };
    }

    [HttpPut("{projectId:guid}/reservation")]
    public Task<IActionResult> Reserve(Guid projectId, CancellationToken ct) =>
        ChangeReservation(projectId, reserve: true, ct);

    [HttpDelete("{projectId:guid}/reservation")]
    public Task<IActionResult> Release(Guid projectId, CancellationToken ct) =>
        ChangeReservation(projectId, reserve: false, ct);

    private async Task<IActionResult> ChangeReservation(
        Guid projectId, bool reserve, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        var result = reserve
            ? await reservations.ReserveAsync(projectId, userId, ct)
            : await reservations.ReleaseAsync(projectId, userId, ct);

        return result switch
        {
            ProjectReservationResult.Updated => NoContent(),
            ProjectReservationResult.NotFound => NotFound(new { message = "Проект не найден." }),
            ProjectReservationResult.Forbidden => Forbid(),
            ProjectReservationResult.Occupied =>
                Conflict(new { message = "Проект уже тестирует другой тестировщик." }),
            _ => throw new InvalidOperationException("Неизвестный результат резервации проекта.")
        };
    }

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

    [HttpPost("{projectId:guid}/deadline-proposals/{proposalId:guid}/decision")]
    [Consumes("application/json")]
    public async Task<IActionResult> DecideDeadlineProposal(
        Guid projectId,
        Guid proposalId,
        [FromBody] DecideDeadlineProposalRequest request,
        CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();

        DeadlineProposalDecisionAction? action = request.Action?.Trim().ToLowerInvariant() switch
        {
            "accept" => DeadlineProposalDecisionAction.Accept,
            "reject" => DeadlineProposalDecisionAction.Reject,
            "custom" or "customdeadline" => DeadlineProposalDecisionAction.CustomDeadline,
            _ => null
        };

        if (action is null)
            return BadRequest(new { message = "Укажите action: accept, reject или custom." });

        var status = await deadlineProposals.DecideAsync(
            projectId, proposalId, UserId, action.Value, request.NewDeadline, ct);

        return status switch
        {
            DecideDeadlineProposalStatus.Decided => NoContent(),
            DecideDeadlineProposalStatus.NotFound => NotFound(new { message = "Запрос не найден." }),
            DecideDeadlineProposalStatus.Forbidden => Forbid(),
            DecideDeadlineProposalStatus.AlreadyDecided =>
                Conflict(new { message = "Решение по этому запросу уже принято." }),
            DecideDeadlineProposalStatus.InvalidDeadline =>
                BadRequest(new { message = "Укажите новый дедлайн не раньше прежнего дедлайна тикета." }),
            _ => throw new InvalidOperationException()
        };
    }
}
