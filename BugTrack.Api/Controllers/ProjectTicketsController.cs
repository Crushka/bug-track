using System.Security.Claims;
using BugTrack.Api.DTOs.Tickets;
using BugTrack.Api.Entities.Enums;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

public sealed record QaReviewRequest(bool Accepted, string Reason = "", DateTime? NewDeadline = null);

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/projects/{projectId:guid}/tickets")]
public sealed class ProjectTicketsController(ProjectTicketService tickets, TicketFixService fixes) : ControllerBase
{
    [HttpGet("{ticketId:guid}")]
    public async Task<IActionResult> GetDetails(Guid projectId, Guid ticketId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var qaId))
            return Unauthorized();

        var ticket = await tickets.GetDetailsAsync(projectId, ticketId, qaId, ct);
        return ticket is null ? NotFound(new { message = "Багтикет не найден." }) : Ok(ticket);
    }

    [HttpGet("{ticketId:guid}/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> GetAttachment(
        Guid projectId, Guid ticketId, Guid attachmentId, [FromQuery] bool preview, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var qaId))
            return Unauthorized();

        var file = await tickets.GetFileAsync(projectId, ticketId, attachmentId, qaId, ct);
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return preview && TicketDetailsQuery.IsPreviewable(file.MimeType)
            ? File(file.Content, file.MimeType)
            : File(file.Content, "application/octet-stream", file.FileName);
    }

    [HttpGet("{ticketId:guid}/fixes/attachments/{attachmentId:guid}")]
    public async Task<IActionResult> GetFixAttachment(
        Guid projectId, Guid ticketId, Guid attachmentId, [FromQuery] bool preview, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var qaId))
            return Unauthorized();

        var file = await tickets.GetFixFileAsync(projectId, ticketId, attachmentId, qaId, ct);
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return preview && TicketDetailsQuery.IsPreviewable(file.MimeType)
            ? File(file.Content, file.MimeType)
            : File(file.Content, "application/octet-stream", file.FileName);
    }

    [HttpPost("{ticketId:guid}/fixes/{fixId:guid}/qa-review")]
    [Consumes("application/json")]
    public async Task<IActionResult> QaReview(
        Guid projectId,
        Guid ticketId,
        Guid fixId,
        [FromBody] QaReviewRequest request,
        CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var qaId))
            return Unauthorized();

        var status = await fixes.ReviewByQaAsync(
            projectId, ticketId, fixId, qaId, request.Accepted, request.Reason, request.NewDeadline, ct);

        return status switch
        {
            ReviewFixStatus.Reviewed => NoContent(),
            ReviewFixStatus.NotFound => NotFound(new { message = "Тикет или фикс не найден." }),
            ReviewFixStatus.Forbidden => Forbid(),
            ReviewFixStatus.InvalidInput =>
                BadRequest(new { message = "При отклонении укажите причину. Максимальная длина — 2000 символов." }),
            ReviewFixStatus.InvalidDeadline =>
                BadRequest(new { message = "При отклонении укажите корректный новый дедлайн не в прошлом." }),
            ReviewFixStatus.InvalidState =>
                Conflict(new { message = "Тикет не ожидает проверки тестировщика." }),
            ReviewFixStatus.AlreadyReviewed =>
                Conflict(new { message = "Этот фикс уже проверен тестировщиком." }),
            _ => throw new InvalidOperationException()
        };
    }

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
