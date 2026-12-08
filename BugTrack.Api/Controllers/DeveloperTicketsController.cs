using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/developer/tickets/{ticketId:guid}")]
public sealed class DeveloperTicketsController(DeveloperTicketService tickets) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid ticketId, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();
        var ticket = await tickets.GetAsync(ticketId, developerId, ct);
        return ticket is null ? NotFound(new { message = "Багтикет не найден." }) : Ok(ticket);
    }

    [HttpPut("reservation")]
    public Task<IActionResult> Reserve(Guid ticketId, CancellationToken ct) =>
        ChangeReservation(ticketId, reserve: true, ct);

    [HttpDelete("reservation")]
    public Task<IActionResult> Release(Guid ticketId, CancellationToken ct) =>
        ChangeReservation(ticketId, reserve: false, ct);

    private async Task<IActionResult> ChangeReservation(Guid ticketId, bool reserve, CancellationToken ct)
    {
        if (!TryGetDeveloperId(out var developerId)) return Unauthorized();

        var result = reserve
            ? await tickets.ReserveAsync(ticketId, developerId, ct)
            : await tickets.ReleaseAsync(ticketId, developerId, ct);
        return result switch
        {
            DeveloperTicketReservationResult.Updated => NoContent(),
            DeveloperTicketReservationResult.NotFound => NotFound(new { message = "Багтикет не найден." }),
            DeveloperTicketReservationResult.Forbidden => Forbid(),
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
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return preview && TicketDetailsQuery.IsPreviewable(file.MimeType)
            ? File(file.Content, file.MimeType)
            : File(file.Content, "application/octet-stream", file.FileName);
    }

    private bool TryGetDeveloperId(out Guid developerId) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out developerId);
}
