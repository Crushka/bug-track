using BugTrack.Api.Authorization;
using BugTrack.Api.DTOs.Admin;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize(Policy = AdminRequirement.PolicyName)]
[Route("api/admin/projects")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminProjectsController(IAdminProjectQueryService projects)
    : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminProjectDetailsResponse>> Get(
        Guid id, CancellationToken cancellationToken)
    {
        var project = await projects.GetAsync(id, cancellationToken);

        if (project is null)
            return NotFound(new { message = "Проект не найден." });

        return Ok(project);
    }
}