using System.Security.Cryptography;
using System.Text;
using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.AspNetCore.WebUtilities;

namespace BugTrack.Api.Services;

public interface IRegistrationInvitationService
{
    Task<string> IssueAsync(
        Guid adminId, RegistrationRole role, CancellationToken cancellationToken);
}

public sealed class RegistrationInvitationService(
    ApplicationDbContext db,
    TimeProvider timeProvider) : IRegistrationInvitationService
{
    public async Task<string> IssueAsync(
        Guid adminId, RegistrationRole role, CancellationToken cancellationToken)
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var createdAt = timeProvider.GetUtcNow().UtcDateTime;

        var invitation = new RegistrationInvitation(
            adminId,
            role,
            HashToken(token),
            createdAt);

        db.RegistrationInvitations.Add(invitation);
        await db.SaveChangesAsync(cancellationToken);

        return token;
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}