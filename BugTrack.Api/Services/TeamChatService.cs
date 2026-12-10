using BugTrack.Api.Data;
using BugTrack.Api.Entities;
using BugTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BugTrack.Api.Services;

public sealed record ChatUpload(
    string FileName, string ContentType, long Size, Func<Stream> OpenReadStream);

public sealed record ChatAttachmentInfo(Guid Id, string FileName);

public sealed record ChatAttachmentDownload(string FileName, byte[] Content);

public sealed record TeamChatMessage(
    Guid Id, string Text, string AuthorName, bool IsMine,
    IReadOnlyList<ChatAttachmentInfo> Attachments);

public enum SendChatResult
{
    Sent,
    InvalidText,
    InvalidAttachments,
    ChatUnavailable
}

public sealed class TeamChatService(ApplicationDbContext db)
{
    private const int MaxFiles = 4;
    private const int MaxFileSize = 5 * 1024 * 1024;

    public async Task<IReadOnlyList<TeamChatMessage>> GetHistoryAsync(
        Guid teamId, Guid userId, CancellationToken ct)
    {
        var history = await db.Messages
            .Where(message => message.Chat.TeamId == teamId)
            .OrderByDescending(message => message.SentAt)
            .ThenByDescending(message => message.Id)
            .Take(50)
            .Select(message => new TeamChatMessage(
                message.Id,
                message.Text,
                message.Author.Name,
                message.AuthorId == userId,
                message.Attachments
                    .Where(file => file.Content != null)
                    .OrderBy(file => file.Id)
                    .Select(file => new ChatAttachmentInfo(file.Id, file.FileName))
                    .ToList()))
            .ToListAsync(ct);

        history.Reverse();
        return history;
    }

    public Task<ChatAttachmentDownload?> GetAttachmentAsync(
        Guid teamId, Guid attachmentId, CancellationToken ct) =>
        db.Attachments
            .Where(file => file.Id == attachmentId
                && file.Message != null
                && file.Message.Chat.TeamId == teamId
                && file.Content != null)
            .Select(file => new ChatAttachmentDownload(file.FileName, file.Content!))
            .SingleOrDefaultAsync(ct);

    public async Task<SendChatResult> SendAsync(
        Guid teamId, Guid userId, string? messageText,
        IReadOnlyList<ChatUpload> uploads, CancellationToken ct)
    {
        var text = messageText?.Trim() ?? "";
        if (text.Length > 4000 || (text.Length == 0 && uploads.Count == 0))
            return SendChatResult.InvalidText;

        if (uploads.Count > MaxFiles)
            return SendChatResult.InvalidAttachments;

        var attachments = new List<Attachment>();

        foreach (var upload in uploads)
        {
            var fileName = Path.GetFileName(upload.FileName.Replace('\\', '/'));
            var contentType = upload.ContentType;
            var isTextFile = fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase);
            var isSupported = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || contentType.Equals("text/plain", StringComparison.OrdinalIgnoreCase)
                || (isTextFile && (contentType.Length == 0
                    || contentType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)));

            if (!isSupported || upload.Size <= 0 || upload.Size > MaxFileSize
                || fileName.Length is 0 or > 255 || fileName.Any(char.IsControl))
            {
                return SendChatResult.InvalidAttachments;
            }

            var content = new byte[(int)upload.Size];
            await using var stream = upload.OpenReadStream();
            await stream.ReadExactlyAsync(content, ct);

            attachments.Add(new Attachment
            {
                FileName = fileName,
                StorageKey = Guid.NewGuid().ToString("N"),
                MimeType = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                    ? contentType
                    : "text/plain",
                SizeBytes = content.Length,
                Content = content
            });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await TeamMembershipLocks.LockTeamAsync(db, teamId, ct);
        await TeamMembershipLocks.LockUserAsync(db, userId, ct);

        var memberIds = await db.Developers
            .Where(developer => developer.DeactivatedAt == null
                && (developer.TeamId == teamId
                    || (developer.LedTeam != null && developer.LedTeam.Id == teamId)))
            .Select(developer => developer.Id)
            .ToListAsync(ct);

        if (!memberIds.Remove(userId))
            return SendChatResult.ChatUnavailable;

        var chatId = await FindChatIdAsync(teamId, ct);
        if (chatId is null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Chats" ("Id", "TeamId")
                VALUES ({Guid.NewGuid()}, {teamId})
                ON CONFLICT ("TeamId") DO NOTHING
                """, ct);

            chatId = await FindChatIdAsync(teamId, ct);
            if (chatId is null) return SendChatResult.ChatUnavailable;
        }

        var message = new Message
        {
            ChatId = chatId.Value,
            AuthorId = userId,
            Text = text,
            Attachments = attachments
        };
        db.Messages.Add(message);

        if (memberIds.Count > 0)
            await UpdateChatNotificationsAsync(memberIds, message.SentAt, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return SendChatResult.Sent;
    }

    private async Task UpdateChatNotificationsAsync(IReadOnlyCollection<Guid> recipientIds, DateTime sentAt,
        CancellationToken ct)
    {
        var chatNotifications = db.Notifications
            .Where(n => n.Type == NotificationType.ChatMessage && recipientIds.Contains(n.RecipientId));

        await chatNotifications.ExecuteUpdateAsync(setters => setters.SetProperty(n => n.CreatedAt, sentAt), ct);
        var notifiedIds = await chatNotifications.Select(n => n.RecipientId).ToListAsync(ct);

        foreach (var recipientId in recipientIds.Except(notifiedIds))
        {
            var notification = NotificationService.Create(recipientId, NotificationType.ChatMessage,
                "Новое сообщение в чате");
            notification.CreatedAt = sentAt;
            db.Notifications.Add(notification);
        }
    }

    private Task<Guid?> FindChatIdAsync(Guid teamId, CancellationToken ct) =>
        db.Chats
            .Where(chat => chat.TeamId == teamId)
            .Select(chat => (Guid?)chat.Id)
            .SingleOrDefaultAsync(ct);
}
