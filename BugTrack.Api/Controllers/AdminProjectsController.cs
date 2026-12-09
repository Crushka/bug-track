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
public sealed class AdminProjectsController(
    IAdminProjectQueryService projects,
    TeamMembershipService memberships) : ControllerBase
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

    [HttpDelete("{projectId:guid}/members/{userId:guid}")]
    public async Task<IActionResult> RemoveMember(
        Guid projectId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var result = await memberships.RemoveFromProjectAsync(
            projectId, userId, cancellationToken);

        return result switch
        {
            ProjectMemberRemovalResult.Removed => NoContent(),
            ProjectMemberRemovalResult.TeamNotFound =>
                NotFound(new { message = "Проект или его команда не найдены." }),
            _ => NotFound(new { message = "Пользователь больше не состоит в этой команде." })
        };
    }
}