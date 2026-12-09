using BugTrack.Api.Data;
using BugTrack.Api.DTOs.Projects;
using Microsoft.EntityFrameworkCore;
using BugTrack.Api.Entities.Enums;

namespace BugTrack.Api.Services;

public enum ProjectListScope
{
    Testing,
    Available
}

public enum ProjectDetailsStatus
{
    Found,
    NotFound,
    Forbidden
}

public enum DeadlineProposalsStatus
{
    Found,
    NotFound,
    Forbidden
}

public sealed record DeadlineProposalsResult(
    DeadlineProposalsStatus Status, DeadlineProposalsResponse? Response = null);

public sealed record ProjectDetailsResult(
    ProjectDetailsStatus Status, ProjectDetailsResponse? Project = null);

public sealed class ProjectQueryService(ApplicationDbContext db)
{
    public async Task<ProjectListResponse?> GetListAsync(
        Guid qaId, ProjectListScope scope, CancellationToken ct)
    {
        if (!await IsQaAsync(qaId, ct))
            return null;

        var projects = scope switch
        {
            ProjectListScope.Testing => db.Projects.Where(p => p.TesterId == qaId),
            ProjectListScope.Available => db.Projects.Where(p => p.TesterId == null),
            _ => throw new ArgumentOutOfRangeException(nameof(scope))
        };

        var items = await projects
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new ProjectListItem(
                p.Id,
                p.Name,
                p.Description,
                p.Team == null
                    ? 0
                    : 1 + p.Team.Members.Count(member => member.Id != p.Team.LeaderId)))
            .ToListAsync(ct);

        return new ProjectListResponse(items);
    }

    public async Task<ProjectDetailsResult> GetDetailsAsync(
    Guid projectId, Guid qaId, CancellationToken ct)
    {
        if (!await IsQaAsync(qaId, ct))
            return new(ProjectDetailsStatus.Forbidden);

        var query = db.Projects
            .AsSplitQuery()
            .Where(p => p.Id == projectId)
            .Select(p => new ProjectDetailsResponse(
                p.Name,
                p.Description,
                p.TesterId == qaId,
                p.TesterId == null,
                p.GitLink,
                p.Team == null ? null : p.Team.Leader.Name,
                p.Team!.Members
                    .Where(member => member.TeamId.HasValue && member.Id != p.Team.LeaderId)
                    .OrderBy(member => member.Name)
                    .ThenBy(member => member.Id)
                    .Select(member => new ProjectMemberResponse(member.Name))
                    .ToList(),
                p.Tickets
                    .OrderBy(ticket => ticket.Deadline)
                    .ThenBy(ticket => ticket.Id)
                    .Select(ticket => new ProjectTicketPreview(
                        ticket.Id,
                        ticket.Name,
                        ticket.Description,
                        ticket.Status != TicketStatus.Closed
                            ? ticket.Reservations
                                .Where(reservation => reservation.EndedAt == null)
                                .Select(reservation => reservation.Assignee.Name)
                                .FirstOrDefault()
                            : null,
                        ticket.Status == TicketStatus.LeadReview
                            ? "На проверке у капитана"
                            : ticket.Status == TicketStatus.QAReview
                                ? "На проверке у тестировщика"
                                : null))
                    .ToList()));

        var project = await query.SingleOrDefaultAsync(ct);

        return project is null
            ? new(ProjectDetailsStatus.NotFound)
            : new(ProjectDetailsStatus.Found, project);
    }

    public async Task<DeadlineProposalsResult> GetDeadlineProposalsAsync(
        Guid projectId, Guid qaId, CancellationToken ct)
    {
        if (!await IsQaAsync(qaId, ct))
            return new(DeadlineProposalsStatus.Forbidden);

        var query = db.Projects
            .Where(project => project.Id == projectId)
            .Select(project => new
            {
                project.TesterId,
                Items = db.DeadlineChangeRequests
                    .Where(proposal => proposal.Ticket.ProjectId == project.Id
                        && project.TesterId == qaId
                        && proposal.Status == RequestStatus.Pending)
                    .OrderByDescending(proposal => proposal.CreatedAt)
                    .ThenBy(proposal => proposal.Id)
                    .Select(proposal => new DeadlineProposalItem(
                        proposal.Id,
                        proposal.TicketId,
                        proposal.Ticket.Name,
                        proposal.PreviousDeadline,
                        proposal.NewDeadline,
                        proposal.Reason))
                    .ToList()
            });

        var project = await query.SingleOrDefaultAsync(ct);
        if (project is null)
            return new(DeadlineProposalsStatus.NotFound);

        if (project.TesterId != qaId)
            return new(DeadlineProposalsStatus.Forbidden);

        return new(DeadlineProposalsStatus.Found, new DeadlineProposalsResponse(project.Items));
    }

private Task<bool> IsQaAsync(Guid qaId, CancellationToken ct) =>
    db.QAs.AnyAsync(qa => qa.Id == qaId, ct);
}
