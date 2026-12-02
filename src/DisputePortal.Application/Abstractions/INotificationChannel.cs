namespace DisputePortal.Application.Abstractions;

public sealed record OutboundMessage(Guid NotificationId, string RecipientEmail, string RecipientName, string Subject, string Body);

/// <summary>External delivery channel (e-mail/SMS). Implementations must be idempotent per <see cref="OutboundMessage.NotificationId"/>.</summary>
public interface INotificationChannel
{
    Task SendAsync(OutboundMessage message, CancellationToken cancellationToken);
}
