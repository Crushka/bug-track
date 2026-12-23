using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text;
using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Data;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace BugTrack.Api.Services;

public enum RegistrationInvitationValidationResult
{
    Valid,
    NotFound,
    NoLongerValid
}

public enum RegistrationResult
{
    Registered,
    InvitationNotFound,
    InvitationNoLongerValid,
    InvalidInput,
    LoginTaken
}

public interface IRegistrationInvitationService
{
    Task<string> IssueAsync(
        Guid adminId, RegistrationRole role, CancellationToken cancellationToken);

    Task<RegistrationInvitationValidationResult> ValidateAsync(
        string? token, CancellationToken cancellationToken);
    
    Task<RegistrationResult> RegisterAsync(
        string? token,
        string? name,
        string? login,
        string? password,
        CancellationToken cancellationToken);
}

public sealed class RegistrationInvitationService(
    ApplicationDbContext db,
    TimeProvider timeProvider,
    IPasswordHasher<User> passwordHasher) : IRegistrationInvitationService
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

    public async Task<RegistrationResult> RegisterAsync(
        string? token,
        string? name,
        string? login,
        string? password,
        CancellationToken cancellationToken)
    {
        if (token is null || !HasValidTokenFormat(token))
            return RegistrationResult.InvitationNotFound;

        var tokenHash = HashToken(token);

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        var invitations = await db.RegistrationInvitations
            .FromSql($"""
                SELECT * FROM "RegistrationInvitations"
                WHERE "TokenHash" = {tokenHash}
                FOR UPDATE
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);

        var invitation = invitations.SingleOrDefault();

        if (invitation is null)
            return RegistrationResult.InvitationNotFound;

        if (!invitation.IsValid(timeProvider.GetUtcNow().UtcDateTime))
            return RegistrationResult.InvitationNoLongerValid;

        var trimmedName = name?.Trim();
        var trimmedLogin = login?.Trim();

        if (trimmedName is null
            || trimmedName.Length < 2
            || !Regex.IsMatch(trimmedName, @"\A\p{L}+(?:[ '’-]\p{L}+)*\z")
            || trimmedLogin is null
            || !Regex.IsMatch(trimmedLogin, @"\A[A-Za-z0-9][A-Za-z0-9._-]+\z")
            || string.IsNullOrWhiteSpace(password)
            || password.Length < 8)
        {
            return RegistrationResult.InvalidInput;
        }

        var loginTaken = await db.Users.AnyAsync(
            user => user.Login == trimmedLogin, cancellationToken);

        if (loginTaken)
            return RegistrationResult.LoginTaken;

        User user = invitation.Role switch
        {
            RegistrationRole.Developer => new Developer
            {
                Name = trimmedName,
                Login = trimmedLogin,
                PasswordHash = ""
            },
            RegistrationRole.QA => new QA
            {
                Name = trimmedName,
                Login = trimmedLogin,
                PasswordHash = ""
            },
            _ => throw new InvalidOperationException("Неизвестный тип аккаунта в приглашении.")
        };

        user.PasswordHash = passwordHasher.HashPassword(user, password);

        var usedAt = timeProvider.GetUtcNow().UtcDateTime;

        if (!invitation.IsValid(usedAt))
            return RegistrationResult.InvitationNoLongerValid;

        db.Users.Add(user);
        invitation.MarkUsed(user, usedAt);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_Users_Login"
        })
        {
            return RegistrationResult.LoginTaken;
        }

        await transaction.CommitAsync(cancellationToken);

        return RegistrationResult.Registered;
    }

    private static bool HasValidTokenFormat(string token) =>
        token.Length == 43
        && token.All(static character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}