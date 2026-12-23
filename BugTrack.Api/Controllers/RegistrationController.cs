using BugTrack.Api.DTOs.Auth;
using BugTrack.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BugTrack.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth/registration")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RegistrationController(
    IRegistrationInvitationService invitations,
    IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("/registration/{token:nonfile}")]
    public IActionResult Page()
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";

        var path = Path.Combine(environment.WebRootPath, "registration", "index.html");

        return PhysicalFile(path, "text/html; charset=utf-8");
    }

    [HttpPost("validate")]
    [Consumes("application/json")]
    public async Task<IActionResult> Validate(
        [FromBody] ValidateRegistrationInvitationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invitations.ValidateAsync(request.Token, cancellationToken);

        return result switch
        {
            RegistrationInvitationValidationResult.Valid => NoContent(),
            RegistrationInvitationValidationResult.NotFound => NotFound(),
            RegistrationInvitationValidationResult.NoLongerValid =>
                StatusCode(StatusCodes.Status410Gone),
            _ => throw new InvalidOperationException("Неизвестный результат проверки приглашения.")
        };
    }

    [HttpPost]
    [Consumes("application/json")]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterByInvitationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await invitations.RegisterAsync(
            request.Token,
            request.Name,
            request.Login,
            request.Password,
            cancellationToken);

        return result switch
        {
            RegistrationResult.Registered => NoContent(),
            RegistrationResult.InvitationNotFound => NotFound(),
            RegistrationResult.InvitationNoLongerValid =>
                StatusCode(StatusCodes.Status410Gone),
            RegistrationResult.InvalidInput => BadRequest(new
            {
                message = "Проверьте имя и логин. В каждом должно быть минимум 2 символа. " +
                        "Используйте буквы в имени и латинские буквы или цифры в логине. " +
                        "Пароль должен содержать минимум 8 символов."
            }),
            RegistrationResult.LoginTaken =>
                Conflict(new { message = "Этот логин уже занят. Выберите другой." }),
            _ => throw new InvalidOperationException("Неизвестный результат регистрации.")
        };
    }
}