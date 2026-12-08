using System.Security.Claims;
using BugTrack.Api.Authorization;
using BugTrack.Api.DTOs.Admin;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize(Policy = AdminRequirement.PolicyName)]
[Route("api/admin/dashboard")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminDashboardController(IAdminDashboardService dashboardService)
    : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminDashboardResponse>> Get(
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId))
            return Forbid();

        var dashboard = await dashboardService.GetAsync(adminId, cancellationToken);

        if (dashboard is null)
            return Forbid();

        return Ok(dashboard);
    }
}