using BugTrack.Api.Data;
using BugTrack.Api.Entities.Enums;
using BugTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record NotificationItemDto(
    Guid Id,
    string Type,
    string Description,
    DateTime CreatedAt,
    DateTime? ReadAt,
    string? Url);

public sealed record NotificationsResponseDto(
    IReadOnlyList<NotificationItemDto> Items,
    int UnreadCount);

public sealed class NotificationService(ApplicationDbContext db)
{
    public async Task<NotificationsResponseDto> GetForUserAsync(
        Guid userId, CancellationToken ct)
    {
        var unreadCount = await db.Notifications
            .CountAsync(n => n.RecipientId == userId, ct);

        var rows = await db.Notifications
            .AsNoTracking()
            .Where(n => n.RecipientId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(50)
            .Select(n => new
            {
                n.Id,
                n.Type,
                n.Description,
                n.CreatedAt,
                n.ReadAt,
                n.TicketId,
                ProjectId = n.Ticket == null ? (Guid?)null : n.Ticket.ProjectId,
                IsQa = n.Recipient is QA
            })
            .ToListAsync(ct);

        var items = rows.Select(n => new NotificationItemDto(
            n.Id,
            FormatType(n.Type),
            n.Description,
            n.CreatedAt,
            n.ReadAt,
            GetDetailsUrl(n.Type, n.TicketId, n.ProjectId, n.IsQa)
        )).ToList();

        return new NotificationsResponseDto(items, unreadCount);
    }

    public async Task<bool> DeleteAsync(Guid notificationId, Guid userId, CancellationToken ct)
    {
        var deleted = await db.Notifications
            .Where(n => n.Id == notificationId && n.RecipientId == userId)
            .ExecuteDeleteAsync(ct);

        return deleted > 0;
    }

    private static string? GetDetailsUrl(NotificationType type, Guid? ticketId, Guid? projectId, bool isQa)
    {
        if (type == NotificationType.ChatMessage)
            return "/main-page-develop/index.html#chat-zone";

        if (ticketId is null)
            return null;

        var ticketUrl = $"/developer-ticket/index.html?ticketId={ticketId}";
        if (!isQa)
            return ticketUrl;

        return projectId.HasValue ? $"{ticketUrl}&projectId={projectId}" : null;
    }

    private static string FormatType(NotificationType type) => type switch
    {
        NotificationType.Team => "team",
        NotificationType.Accepted => "accepted",
        NotificationType.Rejected => "rejected",
        NotificationType.NewDeadline => "newDeadline",
        NotificationType.ChatMessage => "chatMessage",
        NotificationType.SolutionSubmitted => "solutionSubmitted",
        _ => type.ToString()
    };

    public static Notification CreateSolutionSubmitted(Guid recipientId, Guid ticketId) =>
        Create(recipientId, NotificationType.SolutionSubmitted, "Пришло новое решение по тикету", ticketId);

    public static Notification Create(
        Guid recipientId, NotificationType type, string description, Guid? ticketId = null) => new()
        {
            RecipientId = recipientId,
            Type = type,
            Description = description,
            TicketId = ticketId
        };
}
