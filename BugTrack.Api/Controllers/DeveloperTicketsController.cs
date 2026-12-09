using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

public sealed record LeadReviewRequest(bool Accepted, string Reason = "");
public sealed record CreateDeadlineProposalRequest(DateTime? NewDeadline, string? Reason);

public sealed record SubmitFixRequest(string? CommitUrl);

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/developer/tickets/{ticketId:guid}")]
public sealed class DeveloperTicketsController(
    DeveloperTicketService tickets,
    TicketFixService fixes,
    DeadlineProposalService deadlineProposals) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid ticketId, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();
        var ticket = await tickets.GetAsync(ticketId, developerId, ct);
        return ticket is null ? NotFound(new { message = "Багтикет не найден." }) : Ok(ticket);
    }

    [HttpPut("reservation")]
    public Task<IActionResult> Reserve(
        Guid ticketId, [FromQuery] Guid? assigneeId, CancellationToken ct) =>
        ChangeReservation(ticketId, assigneeId, reserve: true, ct);

    [HttpDelete("reservation")]
    public Task<IActionResult> Release(Guid ticketId, CancellationToken ct) =>
        ChangeReservation(ticketId, assigneeId: null, reserve: false, ct);

    private async Task<IActionResult> ChangeReservation(
        Guid ticketId, Guid? assigneeId, bool reserve, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();

        var result = reserve
            ? await tickets.ReserveAsync(ticketId, developerId, assigneeId, ct)
            : await tickets.ReleaseAsync(ticketId, developerId, ct);

        return result switch
        {
            DeveloperTicketReservationResult.Updated => NoContent(),
            DeveloperTicketReservationResult.NotFound => NotFound(new { message = "Багтикет не найден." }),
            DeveloperTicketReservationResult.Forbidden => Forbid(),
            DeveloperTicketReservationResult.InvalidAssignee =>
                BadRequest(new { message = "Указанный разработчик не состоит в вашей команде." }),
            _ => Conflict(new { message = reserve
                ? "Багтикет уже занят или недоступен для резервации."
                : "Резервацию этого багтикета сейчас нельзя снять." })
        };
    }

    [HttpGet("attachments/{attachmentId:guid}")]
    public async Task<IActionResult> GetAttachment(
        Guid ticketId, Guid attachmentId, [FromQuery] bool preview, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();
        var file = await tickets.GetFileAsync(ticketId, attachmentId, developerId, ct);
        return ServeAttachment(file, preview);
    }

    [HttpPost("fixes")]
    [Consumes("application/json")]
    public async Task<IActionResult> SubmitFix(
        Guid ticketId,
        [FromBody] SubmitFixRequest request,
        CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();

        var result = await fixes.SubmitFixAsync(ticketId, developerId, request.CommitUrl, ct);

        return result.Status switch
        {
            SubmitFixStatus.Submitted => StatusCode(StatusCodes.Status201Created, new
            {
                id = result.FixSubmissionId,
                ticketStatus = result.NextTicketStatus.ToString()
            }),
            SubmitFixStatus.NotFound => NotFound(new { message = "Багтикет не найден." }),
            SubmitFixStatus.Forbidden => Forbid(),
            SubmitFixStatus.InvalidInput =>
                BadRequest(new { message = "Укажите корректную ссылку на коммит." }),
            SubmitFixStatus.InvalidState =>
                Conflict(new { message = "По этому багтикету сейчас нельзя отправить решение." }),
            _ => throw new InvalidOperationException()
        };
    }

    [HttpPost("fixes/{fixId:guid}/lead-review")]
    [Consumes("application/json")]
    public async Task<IActionResult> LeadReview(
        Guid ticketId, Guid fixId, [FromBody] LeadReviewRequest request, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();

        var status = await fixes.ReviewByLeadAsync(
            ticketId, fixId, developerId, request.Accepted, request.Reason, ct);

        return status switch
        {
            ReviewFixStatus.Reviewed => NoContent(),
            ReviewFixStatus.NotFound => NotFound(new { message = "Тикет или фикс не найден." }),
            ReviewFixStatus.Forbidden => Forbid(),
            ReviewFixStatus.InvalidInput =>
                BadRequest(new { message = "При отклонении укажите причину. Максимальная длина — 2000 символов." }),
            ReviewFixStatus.InvalidState =>
                Conflict(new { message = "Тикет не ожидает проверки капитана." }),
            ReviewFixStatus.Superseded =>
                Conflict(new { message = "Разработчик уже прислал другое решение. Проверьте новую ссылку." }),
            ReviewFixStatus.AlreadyReviewed =>
                Conflict(new { message = "Этот фикс уже проверен капитаном." }),
            _ => throw new InvalidOperationException()
        };
    }

    [HttpPost("deadline-proposals")]
    [Consumes("application/json")]
    public async Task<IActionResult> ProposeDeadline(
        Guid ticketId, [FromBody] CreateDeadlineProposalRequest request, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();

        var result = await deadlineProposals.CreateAsync(
            ticketId, developerId, request.NewDeadline, request.Reason, ct);

        return result.Status switch
        {
            CreateDeadlineProposalStatus.Created =>
                StatusCode(StatusCodes.Status201Created, new { id = result.ProposalId }),
            CreateDeadlineProposalStatus.NotFound => NotFound(new { message = "Багтикет не найден." }),
            CreateDeadlineProposalStatus.Forbidden => Forbid(),
            CreateDeadlineProposalStatus.InvalidInput =>
                BadRequest(new { message = "Укажите причину переноса дедлайна." }),
            CreateDeadlineProposalStatus.InvalidDeadline =>
                BadRequest(new { message = "Новый дедлайн не может быть в прошлом." }),
            CreateDeadlineProposalStatus.TicketClosed =>
                Conflict(new { message = "Нельзя изменить дедлайн закрытого тикета." }),
            CreateDeadlineProposalStatus.NoAssignedTester =>
                Conflict(new { message = "К проекту не привязан тестировщик." }),
            CreateDeadlineProposalStatus.AttemptAlreadyUsed =>
                Conflict(new { message = "Дедлайн этого тикета уже обжаловали. Повторное обжалование недоступно." }),
            _ => throw new InvalidOperationException()
        };
    }

    private IActionResult ServeAttachment(TicketAttachmentFile? file, bool preview)
    {
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return preview && TicketDetailsQuery.IsPreviewable(file.MimeType)
            ? File(file.Content, file.MimeType)
            : File(file.Content, "application/octet-stream", file.FileName);
    }

    private bool TryGetDeveloperId(out Guid developerId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out developerId);
}
