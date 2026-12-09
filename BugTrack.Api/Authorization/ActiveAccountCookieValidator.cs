using System.Security.Claims;
using BugTrack.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Authorization;

public sealed class ActiveAccountCookieValidator(ApplicationDbContext db)
{
    public async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var isActive = Guid.TryParse(
                context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId)
            && await db.Users.AnyAsync(
                user => user.Id == userId && user.DeactivatedAt == null,
                context.HttpContext.RequestAborted);

        if (isActive)
            return;

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(context.Scheme.Name);
    }
}