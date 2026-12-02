using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Notifications;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Notifications;

public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Message,
    Guid? DisputeId,
    DateTimeOffset CreatedAt,
    bool IsRead,
    NotificationDeliveryStatus DeliveryStatus,
    DateTimeOffset? DeliveredAt);

public sealed record NotificationFeedDto(IReadOnlyList<NotificationDto> Items, int UnreadCount);

public static class NotificationErrors
{
    public static readonly Error NotFound = Error.NotFound("notification.not_found", "Notification not found.");
}

public sealed class GetNotificationsHandler(IApplicationDbContext db)
{
    public const int FeedSize = 20;

    public async Task<NotificationFeedDto> HandleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var mine = db.Notifications.AsNoTracking().Where(n => n.CustomerId == customerId);

        var items = await mine
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(FeedSize)
            .Select(n => new NotificationDto(
                n.Id, n.Title, n.Message, n.DisputeId, n.CreatedAt, n.ReadAt != null, n.DeliveryStatus, n.DeliveredAt))
            .ToListAsync(cancellationToken);

        var unreadCount = await mine.CountAsync(n => n.ReadAt == null, cancellationToken);

        return new NotificationFeedDto(items, unreadCount);
    }
}

public sealed class MarkNotificationReadHandler(IApplicationDbContext db, TimeProvider timeProvider)
{
    public async Task<Result> HandleAsync(Guid customerId, Guid notificationId, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications
            .SingleOrDefaultAsync(n => n.Id == notificationId && n.CustomerId == customerId, cancellationToken);

        if (notification is null)
        {
            return NotificationErrors.NotFound;
        }

        notification.MarkRead(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed class MarkAllNotificationsReadHandler(IApplicationDbContext db, TimeProvider timeProvider)
{
    public async Task<int> HandleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var unread = await db.Notifications
            .Where(n => n.CustomerId == customerId && n.ReadAt == null)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        unread.ForEach(n => n.MarkRead(now));

        await db.SaveChangesAsync(cancellationToken);
        return unread.Count;
    }
}
