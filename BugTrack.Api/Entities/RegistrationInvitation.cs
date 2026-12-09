using BugTrack.Api.Entities.Enums;

namespace BugTrack.Api.Entities;

public sealed class RegistrationInvitation
{
    private RegistrationInvitation()
    {
    }

    public RegistrationInvitation(
        Guid issuedByAdminId,
        RegistrationRole role,
        string tokenHash,
        DateTime createdAt)
    {
        IssuedByAdminId = issuedByAdminId;
        Role = role;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = createdAt.AddHours(24);
    }

    public Guid Id { get; private set; } = Guid.NewGuid();

    public string TokenHash { get; private set; } = null!;

    public RegistrationRole Role { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public DateTime? UsedAt { get; private set; }

    public Guid IssuedByAdminId { get; private set; }

    public Admin IssuedByAdmin { get; private set; } = null!;

    public Guid? RegisteredUserId { get; private set; }

    public User? RegisteredUser { get; private set; }

    public bool IsValid(DateTime atUtc) =>
        UsedAt is null
        && RegisteredUserId is null
        && atUtc < ExpiresAt;
    
    public void MarkUsed(User registeredUser, DateTime atUtc)
    {
        if (!IsValid(atUtc))
            throw new InvalidOperationException("Приглашение больше не действует.");

        RegisteredUser = registeredUser;
        RegisteredUserId = registeredUser.Id;
        UsedAt = atUtc;
    }
}