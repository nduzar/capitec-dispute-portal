using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Notifications;

public enum NotificationDeliveryStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
}

/// <summary>
/// A customer-facing message. It is shown in-app immediately and also acts as an outbox record:
/// it is written in the same transaction as the business change, then delivered (simulated e-mail)
/// asynchronously with retries, so a confirmation can never be lost or sent for a rolled-back change.
/// </summary>
public sealed class Notification : Entity
{
    public const int MaxDeliveryAttempts = 5;

    private Notification()
    {
    }

    public Guid CustomerId { get; private set; }

    public Guid? DisputeId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Message { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public NotificationDeliveryStatus DeliveryStatus { get; private set; }

    public int DeliveryAttempts { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public string? LastDeliveryError { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static Notification Create(Guid customerId, string title, string message, Guid? disputeId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new Notification
        {
            CustomerId = customerId,
            DisputeId = disputeId,
            Title = title,
            Message = message,
            CreatedAt = now,
            DeliveryStatus = NotificationDeliveryStatus.Pending,
        };
    }

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;

    public void MarkDelivered(DateTimeOffset now)
    {
        DeliveryAttempts++;
        DeliveryStatus = NotificationDeliveryStatus.Sent;
        DeliveredAt = now;
        LastDeliveryError = null;
    }

    public void RecordDeliveryFailure(string error)
    {
        DeliveryAttempts++;
        LastDeliveryError = error.Length > 500 ? error[..500] : error;

        if (DeliveryAttempts >= MaxDeliveryAttempts)
        {
            DeliveryStatus = NotificationDeliveryStatus.Failed;
        }
    }
}
