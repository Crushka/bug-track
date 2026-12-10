using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

public sealed record SendChatMessageRequest(string? Text);

[Authorize]
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WorkspaceController(
    IUserProfileService profiles,
    DeveloperDashboardService dashboardService,
    TeamChatService chatService) : ControllerBase
{
    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : Guid.Empty;

    [HttpGet("/workspace")]
    public async Task<IActionResult> Home(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        return profile is null ? Challenge() : Redirect(profile.HomePath);
    }

    [HttpGet("/main-page-develop")]
    [HttpGet("/main-page-develop/index.html")]
    public async Task<IActionResult> DeveloperPage(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        if (profile is null) return Challenge();
        if (profile.TeamId is null) return Redirect(profile.HomePath);

        var path = Path.Combine(AppContext.BaseDirectory, "ProtectedPages", "developer.html");
        return PhysicalFile(path, "text/html; charset=utf-8");
    }

    [HttpGet("/api/developer/dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        if (profile is null) return Unauthorized();
        if (profile.TeamId is not Guid teamId) return Forbid();

        var dashboard = await dashboardService.GetAsync(teamId, UserId, ct);
        if (dashboard is null) return Forbid();

        return Ok(new
        {
            profile.Name,
            profile.Role,
            dashboard.ProjectName,
            dashboard.RepositoryUrl,
            dashboard.DeveloperCount,
            dashboard.ReservedTickets,
            dashboard.FreeTickets
        });
    }

    [HttpGet("/api/developer/chat")]
    public async Task<IActionResult> ChatHistory(CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        if (profile is null) return Unauthorized();
        if (profile.TeamId is not Guid teamId) return Forbid();

        return Ok(await chatService.GetHistoryAsync(teamId, UserId, ct));
    }

    [HttpPost("/api/developer/chat")]
    [Consumes("application/json")]
    public Task<IActionResult> SendChatMessage(
        [FromBody] SendChatMessageRequest request, CancellationToken ct) =>
        SendChatMessageCore(request.Text, [], ct);

    [HttpPost("/api/developer/chat")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public Task<IActionResult> SendChatMessageWithFiles(
        [FromForm] string? text, [FromForm] List<IFormFile>? files, CancellationToken ct)
    {
        var uploads = files?.Select(file => new ChatUpload(
            file.FileName, file.ContentType, file.Length, file.OpenReadStream)).ToArray() ?? [];

        return SendChatMessageCore(text, uploads, ct);
    }

    [HttpGet("/api/developer/chat/attachments/{id:guid}")]
    public async Task<IActionResult> DownloadChatAttachment(Guid id, CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        if (profile is null) return Unauthorized();
        if (profile.TeamId is not Guid teamId) return Forbid();

        var file = await chatService.GetAttachmentAsync(teamId, id, ct);
        if (file is null) return NotFound();

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(file.Content, "application/octet-stream", file.FileName);
    }

    private async Task<IActionResult> SendChatMessageCore(
        string? text, IReadOnlyList<ChatUpload> uploads, CancellationToken ct)
    {
        var profile = await profiles.GetAsync(UserId, ct);
        if (profile is null) return Unauthorized();
        if (profile.TeamId is not Guid teamId) return Forbid();

        var result = await chatService.SendAsync(teamId, UserId, text, uploads, ct);

        return result switch
        {
            SendChatResult.Sent => NoContent(),
            SendChatResult.InvalidText =>
                BadRequest(new { message = "Добавьте файл или введите текст до 4000 символов." }),
            SendChatResult.InvalidAttachments =>
                BadRequest(new { message = "Можно прикрепить до 4 изображений или TXT-файлов размером до 5 МБ каждый." }),
            _ => Conflict(new { message = "Чат команды пока недоступен." })
        };
    }
}
