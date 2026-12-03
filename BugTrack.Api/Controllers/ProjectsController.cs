using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProjectsController(ProjectQueryService projects, ProjectReservationService reservations) : ControllerBase
{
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
}