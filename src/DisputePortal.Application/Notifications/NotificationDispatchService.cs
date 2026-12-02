using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DisputePortal.Application.Notifications;

public sealed class NotificationDispatchOptions
{
    public const string SectionName = "Notifications";

    public bool DispatchEnabled { get; set; } = true;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(3);

    public int BatchSize { get; set; } = 25;

    public bool IsValid() => PollInterval > TimeSpan.Zero && BatchSize is > 0 and <= 500;
}

/// <summary>
/// Outbox relay: delivers pending notifications through the external channel with bounded retries.
/// A failure only affects that one message; it is retried on the next run until
/// <see cref="Notification.MaxDeliveryAttempts"/> is reached.
/// </summary>
public sealed partial class NotificationDispatchService(
    IApplicationDbContext db,
    INotificationChannel channel,
    TimeProvider timeProvider,
    IOptions<NotificationDispatchOptions> options,
    ILogger<NotificationDispatchService> logger)
{
    public async Task<int> DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var pending = await (
                from notification in db.Notifications
                join customer in db.Customers on notification.CustomerId equals customer.Id
                where notification.DeliveryStatus == NotificationDeliveryStatus.Pending
                orderby notification.CreatedAt
                select new { Notification = notification, customer.Email, customer.FirstName })
            .Take(options.Value.BatchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return 0;
        }

        foreach (var item in pending)
        {
            var notification = item.Notification;
            try
            {
                await channel.SendAsync(
                    new OutboundMessage(notification.Id, item.Email, item.FirstName, notification.Title, notification.Message),
                    cancellationToken);

                notification.MarkDelivered(timeProvider.GetUtcNow());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                notification.RecordDeliveryFailure(ex.Message);
                LogDeliveryFailed(logger, ex, notification.Id, notification.DeliveryAttempts);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();
        return pending.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Delivery of notification {NotificationId} failed (attempt {Attempt})")]
    private static partial void LogDeliveryFailed(ILogger logger, Exception exception, Guid notificationId, int attempt);
}
