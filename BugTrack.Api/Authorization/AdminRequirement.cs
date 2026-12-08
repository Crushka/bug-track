using System.Security.Claims;
using BugTrack.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Authorization;

public sealed class AdminRequirement : IAuthorizationRequirement
{
    public const string PolicyName = "AdminOnly";
}

public sealed class AdminAuthorizationHandler(ApplicationDbContext db)
    : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AdminRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return;

        var cancellationToken = context.Resource is HttpContext httpContext
            ? httpContext.RequestAborted
            : CancellationToken.None;

        var isAdmin = await db.Admins.AnyAsync(
            admin => admin.Id == userId && admin.DeactivatedAt == null,
            cancellationToken);

        if (isAdmin)
            context.Succeed(requirement);
    }
}