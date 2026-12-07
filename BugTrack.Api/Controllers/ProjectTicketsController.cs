using System.Security.Claims;
using BugTrack.Api.DTOs.Tickets;
using BugTrack.Api.Entities.Enums;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}/tickets")]
public sealed class ProjectTicketsController(ProjectTicketService tickets) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ProjectTicketService.MaxRequestBytes)]
    public async Task<IActionResult> Create(
        Guid projectId, [FromForm] CreateTicketRequest request, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var authorId))
            return Unauthorized();

        var uploads = request.Files.Select(file => new TicketUpload(
            file.FileName, file.ContentType, file.Length, file.OpenReadStream)).ToArray();

        var command = new CreateTicketCommand(
            request.Name, request.Description, (Priority)(request.Priority - 1),
            request.Deadline!.Value, request.ReproSteps, uploads);

        var result = await tickets.CreateAsync(projectId, authorId, command, ct);

        return result.Status switch
        {
            CreateTicketStatus.Created =>
                StatusCode(StatusCodes.Status201Created, new CreateTicketResponse(result.TicketId)),
            CreateTicketStatus.ProjectNotFound =>
                NotFound(new { message = "Проект не найден." }),
            CreateTicketStatus.Forbidden => Forbid(),
            CreateTicketStatus.InvalidSteps =>
                BadRequest(new { message = "Добавьте хотя бы один шаг длиной до 120 символов." }),
            CreateTicketStatus.InvalidAttachments =>
                BadRequest(new { message = "Можно прикреплять изображения и файлы .txt." }),
            _ => throw new InvalidOperationException("Неизвестный результат создания тикета.")
        };
    }
}