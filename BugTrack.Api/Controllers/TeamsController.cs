using System.Security.Claims;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

public sealed record TransferLeadershipRequest(Guid NewLeaderId);

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/teams")]
public sealed class TeamsController(
    TeamQueryService teams,
    TeamMembershipService memberships) : ControllerBase
{
    private Guid? CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet("current")]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Unauthorized();

        var overview = await teams.GetOverviewAsync(userId, ct);
        return overview is null ? Forbid() : Ok(overview);
    }

    [HttpGet("current/members/{memberId:guid}")]
    public async Task<IActionResult> Member(Guid memberId, CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Unauthorized();

        var result = await teams.GetMemberAsync(userId, memberId, ct);
        if (!result.HasTeam) return Forbid();
        return result.Member is null ? NotFound() : Ok(result.Member);
    }

    [HttpDelete("{teamId:guid}/members/me")]
    public async Task<IActionResult> Leave(Guid teamId, CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Unauthorized();

        return await memberships.LeaveAsync(teamId, userId, ct) ? NoContent() : Forbid();
    }

    [HttpGet("/team-page/index.html")]
    public Task<IActionResult> TeamPage(CancellationToken ct) =>
        ProtectedTeamPage("team-overview.html", ct);

    [HttpGet("/team-page/tickets.html")]
    public Task<IActionResult> TicketsPage(CancellationToken ct) =>
        ProtectedTeamPage("team-tickets.html", ct);

    [HttpPut("{teamId:guid}/leader")]
    [Consumes("application/json")]
    public async Task<IActionResult> TransferLeadership(
        Guid teamId, [FromBody] TransferLeadershipRequest request, CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Unauthorized();

        var status = await memberships.TransferLeadershipAsync(
            teamId, userId, request.NewLeaderId, ct);

        return status switch
        {
            TransferLeadershipStatus.Transferred => NoContent(),
            TransferLeadershipStatus.Forbidden => Forbid(),
            TransferLeadershipStatus.MemberNotFound =>
                NotFound(new { message = "Участник не найден в команде." }),
            TransferLeadershipStatus.SameLeader =>
                BadRequest(new { message = "Вы уже являетесь капитаном." }),
            _ => throw new InvalidOperationException()
        };
    }

    [HttpDelete("{teamId:guid}")]
    public async Task<IActionResult> Dismiss(Guid teamId, CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Unauthorized();
        return await memberships.DismissTeamAsync(teamId, userId, ct) ? NoContent() : Forbid();
    }

    private async Task<IActionResult> ProtectedTeamPage(string fileName, CancellationToken ct)
    {
        if (CurrentUserId is not Guid userId) return Challenge();
        if (!await teams.HasTeamAsync(userId, ct)) return Forbid();

        var path = Path.Combine(AppContext.BaseDirectory, "ProtectedPages", fileName);
        return PhysicalFile(path, "text/html; charset=utf-8");
    }
}