using BugTrack.Api.Authorization;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[Authorize(Policy = AdminRequirement.PolicyName)]
[Route("api/admin/users")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminUsersController(IAccountDeactivationService accounts)
    : ControllerBase
{
    [HttpDelete("{userId:guid}")]
    public async Task<IActionResult> Deactivate(
        Guid userId, CancellationToken cancellationToken)
    {
        var result = await accounts.DeactivateAsync(userId, cancellationToken);

        return result switch
        {
            AccountDeactivationResult.Deactivated => NoContent(),
            AccountDeactivationResult.NotFound =>
                NotFound(new { message = "Пользователь не найден." }),
            AccountDeactivationResult.AlreadyDeactivated =>
                Conflict(new { message = "Аккаунт уже отключён." }),
            AccountDeactivationResult.TeamChanged =>
                Conflict(new { message = "Состав команды изменился. Обновите список и повторите действие." }),
            _ => throw new InvalidOperationException("Неизвестный результат отключения аккаунта.")
        };
    }
}