using System.Security.Claims;
using BugTrack.Api.Authorization;
using BugTrack.Api.DTOs.Admin;
using BugTrack.Api.Entities.Enums;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize(Policy = AdminRequirement.PolicyName)]
[Route("api/admin/registration-invitations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminRegistrationInvitationsController(
    IRegistrationInvitationService invitations) : ControllerBase
{
    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<CreateRegistrationInvitationResponse>> Create(
        [FromBody] CreateRegistrationInvitationRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId))
            return Forbid();

        RegistrationRole? role = request.Role switch
        {
            nameof(RegistrationRole.Developer) => RegistrationRole.Developer,
            nameof(RegistrationRole.QA) => RegistrationRole.QA,
            _ => null
        };

        if (role is null)
            return BadRequest(new { message = "Допустимые роли: Developer и QA." });

        var token = await invitations.IssueAsync(adminId, role.Value, cancellationToken);
        var response = new CreateRegistrationInvitationResponse($"/registration/{token}");

        return StatusCode(StatusCodes.Status201Created, response);
    }
}