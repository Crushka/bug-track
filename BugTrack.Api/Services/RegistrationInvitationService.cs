using System.Security.Cryptography;
using System.Text;
using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum RegistrationInvitationValidationResult
{
    Valid,
    NotFound,
    NoLongerValid
}

public interface IRegistrationInvitationService
{
    Task<string> IssueAsync(
        Guid adminId, RegistrationRole role, CancellationToken cancellationToken);

    Task<RegistrationInvitationValidationResult> ValidateAsync(
        string? token, CancellationToken cancellationToken);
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

public async Task<RegistrationInvitationValidationResult> ValidateAsync(
    string? token, CancellationToken cancellationToken)
    {
        if (token is null || !HasValidTokenFormat(token))
            return RegistrationInvitationValidationResult.NotFound;

        var tokenHash = HashToken(token);

        var invitation = await db.RegistrationInvitations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                candidate => candidate.TokenHash == tokenHash,
                cancellationToken);

        if (invitation is null)
            return RegistrationInvitationValidationResult.NotFound;

        return invitation.IsValid(timeProvider.GetUtcNow().UtcDateTime)
            ? RegistrationInvitationValidationResult.Valid
            : RegistrationInvitationValidationResult.NoLongerValid;
    }

    private static bool HasValidTokenFormat(string token) =>
        token.Length == 43
        && token.All(static character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}