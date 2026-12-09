using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public enum CreateProjectStatus
{
    Created,
    Forbidden,
    AlreadyInTeam,
    InvalidInput,
    InviteCodeTaken
}

public sealed record CreateProjectResult(
    CreateProjectStatus Status,
    Guid? ProjectId = null,
    Guid? TeamId = null);

public enum JoinProjectStatus
{
    Joined,
    Forbidden,
    AlreadyInTeam,
    NotFound
}

public sealed record JoinProjectResult(
    JoinProjectStatus Status,
    Guid? ProjectId = null);

public sealed class ProjectService(ApplicationDbContext db)
{
    public async Task<CreateProjectResult> CreateAsync(
        Guid userId,
        string? name,
        string? description,
        string? repositoryUrl,
        string? inviteCode,
        CancellationToken ct)
    {
        var trimmedName = name?.Trim() ?? "";
        var trimmedDescription = description?.Trim() ?? "";
        var trimmedInviteCode = inviteCode?.Trim() ?? "";
        var trimmedRepoUrl = repositoryUrl?.Trim() ?? "";

        if (trimmedName.Length == 0
            || trimmedDescription.Length == 0
            || trimmedInviteCode.Length == 0
            || !Uri.TryCreate(trimmedRepoUrl, UriKind.Absolute, out var repoUri)
            || (repoUri.Scheme != Uri.UriSchemeHttp && repoUri.Scheme != Uri.UriSchemeHttps))
        {
            return new CreateProjectResult(CreateProjectStatus.InvalidInput);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await TeamMembershipLocks.LockUserAsync(db, userId, ct);

        var developer = await db.Developers
            .Include(d => d.LedTeam)
            .SingleOrDefaultAsync(d => d.Id == userId, ct);

        if (developer is null || !developer.IsActive())
            return new CreateProjectResult(CreateProjectStatus.Forbidden);

        if (developer.TeamId is not null || developer.LedTeam is not null)
            return new CreateProjectResult(CreateProjectStatus.AlreadyInTeam);

        var inviteExists = await db.Teams
            .AnyAsync(t => t.InviteCode == trimmedInviteCode, ct);

        if (inviteExists)
            return new CreateProjectResult(CreateProjectStatus.InviteCodeTaken);

        var project = new Project
        {
            Name = trimmedName,
            Description = trimmedDescription,
            GitLink = trimmedRepoUrl
        };

        var team = new Team
        {
            InviteCode = trimmedInviteCode,
            Project = project,
            LeaderId = developer.Id
        };

        var chat = new Chat
        {
            Team = team
        };

        db.Projects.Add(project);
        db.Teams.Add(team);
        db.Chats.Add(chat);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            return new CreateProjectResult(CreateProjectStatus.InviteCodeTaken);
        }

        return new CreateProjectResult(CreateProjectStatus.Created, project.Id, team.Id);
    }

    public async Task<JoinProjectResult> JoinAsync(
        Guid userId, string? inviteCode, CancellationToken ct)
    {
        var trimmedInviteCode = inviteCode?.Trim() ?? "";
        if (trimmedInviteCode.Length == 0)
            return new JoinProjectResult(JoinProjectStatus.NotFound);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var teamId = await db.Teams
            .Where(team => team.InviteCode == trimmedInviteCode)
            .Select(team => (Guid?)team.Id)
            .SingleOrDefaultAsync(ct);

        if (teamId is not Guid id)
            return new JoinProjectResult(JoinProjectStatus.NotFound);

        await TeamMembershipLocks.LockTeamAsync(db, id, ct);
        await TeamMembershipLocks.LockUserAsync(db, userId, ct);

        var developer = await db.Developers
            .Include(member => member.LedTeam)
            .SingleOrDefaultAsync(member => member.Id == userId, ct);

        if (developer is null || !developer.IsActive())
            return new JoinProjectResult(JoinProjectStatus.Forbidden);

        if (developer.TeamId is not null || developer.LedTeam is not null)
            return new JoinProjectResult(JoinProjectStatus.AlreadyInTeam);

        var team = await db.Teams
            .Where(team => team.Id == id && team.InviteCode == trimmedInviteCode)
            .Select(team => new { team.Id, team.ProjectId, team.LeaderId })
            .SingleOrDefaultAsync(ct);

        if (team is null)
            return new JoinProjectResult(JoinProjectStatus.NotFound);

        developer.TeamId = team.Id;
        
        db.Notifications.Add(NotificationService.Create(
            team.LeaderId,
            NotificationType.Team,
            $"Разработчик {developer.Name} присоединился к команде."));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new JoinProjectResult(JoinProjectStatus.Joined, team.ProjectId);
    }
}