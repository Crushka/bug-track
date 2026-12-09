using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record TicketUpload(string FileName, string ContentType, long Size, Func<Stream> OpenReadStream);

public sealed record CreateTicketCommand(
    string Name, string Description, Priority Priority, DateOnly Deadline,
    IReadOnlyList<string> ReproSteps, IReadOnlyList<TicketUpload> Files);

public enum CreateTicketStatus
{
    Created,
    ProjectNotFound,
    Forbidden,
    InvalidSteps,
    InvalidAttachments,
    TooManyAttachments,
}

public sealed record CreateTicketResult(CreateTicketStatus Status, Guid TicketId = default);

public sealed class ProjectTicketService(ApplicationDbContext db)
{
    public const int MaxRequestBytes = 21 * 1024 * 1024;
    public const int MaxAttachments = 10;

    public Task<TicketDetails?> GetDetailsAsync(Guid projectId, Guid ticketId, Guid qaId, CancellationToken ct) =>
    TicketDetailsQuery.GetAsync(db, VisibleTickets(projectId, qaId), ticketId, developerId: null, ct);

    public Task<TicketAttachmentFile?> GetFileAsync(
        Guid projectId, Guid ticketId, Guid attachmentId, Guid qaId, CancellationToken ct) =>
        TicketDetailsQuery.GetFileAsync(VisibleTickets(projectId, qaId), ticketId, attachmentId, ct);

    private IQueryable<Ticket> VisibleTickets(Guid projectId, Guid qaId) =>
        db.Tickets.Where(ticket => ticket.ProjectId == projectId && db.QAs.Any(qa => qa.Id == qaId));

    public async Task<CreateTicketResult> CreateAsync(
        Guid projectId, Guid authorId, CreateTicketCommand command, CancellationToken ct)
    {
        if (command.Files.Count > MaxAttachments)
            return new(CreateTicketStatus.TooManyAttachments);
            
        var steps = command.ReproSteps.Select(step => step?.Trim() ?? "").ToList();
        if (steps.Count == 0 || steps.Any(step => step.Length is 0 or > 120))
            return new(CreateTicketStatus.InvalidSteps);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await TeamMembershipLocks.LockUserAsync(db, authorId, ct);

        if (!await db.QAs.AnyAsync(qa => qa.Id == authorId && qa.DeactivatedAt == null, ct))
            return new(CreateTicketStatus.Forbidden);

        var projects = await db.Projects
            .FromSql($"""
                SELECT * FROM "Projects" WHERE "Id" = {projectId} FOR SHARE
                """)
            .AsNoTracking()
            .ToListAsync(ct);

        var project = projects.SingleOrDefault();
        if (project is null)
            return new(CreateTicketStatus.ProjectNotFound);

        if (project.TesterId != authorId)
            return new(CreateTicketStatus.Forbidden);

        var attachments = new List<Attachment>();
        foreach (var upload in command.Files)
        {
            var attachment = await ReadAttachmentAsync(upload, ct);
            if (attachment is null)
                return new(CreateTicketStatus.InvalidAttachments);

            attachments.Add(attachment);
        }

        var ticket = new Ticket
        {
            Name = command.Name.Trim(),
            Description = command.Description.Trim(),
            Priority = command.Priority,
            Deadline = command.Deadline.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            ReproSteps = steps,
            ProjectId = projectId,
            AuthorId = authorId,
            Attachments = attachments
        };

        db.Tickets.Add(ticket);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new(CreateTicketStatus.Created, ticket.Id);
    }

    private static async Task<Attachment?> ReadAttachmentAsync(
        TicketUpload upload, CancellationToken ct)
    {
        var fileName = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        var isImage = upload.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);
        var isText = fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);

        if ((!isImage && !isText) || fileName.Length is 0 or > 255
            || fileName is "." or ".." || fileName.Any(char.IsControl)
            || upload.Size is < 0 or > MaxRequestBytes)
        {
            return null;
        }

        var content = new byte[(int)upload.Size];
        await using var stream = upload.OpenReadStream();
        await stream.ReadExactlyAsync(content, ct);

        return new Attachment
        {
            FileName = fileName,
            StorageKey = Guid.NewGuid().ToString("N"),
            MimeType = isImage ? upload.ContentType : "text/plain",
            SizeBytes = content.Length,
            Content = content
        };
    }
}
