using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProjectsController(ProjectQueryService projects) : ControllerBase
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
}