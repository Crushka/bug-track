using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/notifications")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(NotificationService notificationService) : ControllerBase
{
    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();

        var response = await notificationService.GetForUserAsync(UserId, ct);
        return Ok(response);
    }
    [HttpDelete("{notificationId:guid}")]
    public async Task<IActionResult> Delete(Guid notificationId, CancellationToken ct)
    {
        if (UserId == Guid.Empty) return Unauthorized();

        return await notificationService.DeleteAsync(notificationId, UserId, ct)
            ? NoContent()
            : NotFound();
    }
}