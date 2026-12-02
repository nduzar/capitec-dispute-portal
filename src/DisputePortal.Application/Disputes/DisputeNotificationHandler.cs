using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;

namespace DisputePortal.Application.Disputes;

/// <summary>Turns dispute lifecycle events into customer notifications (the simulated confirmations).</summary>
public sealed class DisputeNotificationHandler(IApplicationDbContext db)
    : IDomainEventHandler<DisputeSubmitted>, IDomainEventHandler<DisputeStatusChanged>
{
    public Task HandleAsync(DisputeSubmitted domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        db.Notifications.Add(Notification.Create(
            domainEvent.CustomerId,
            $"Dispute {domainEvent.Reference} received",
            $"We've received your dispute for {Formatting.Rand(domainEvent.Amount)} at {domainEvent.MerchantName}. " +
            $"Your reference number is {domainEvent.Reference}. We'll keep you updated as it progresses.",
            domainEvent.DisputeId,
            domainEvent.OccurredAt));

        return Task.CompletedTask;
    }

    public Task HandleAsync(DisputeStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        (string Title, string Message)? content = domainEvent.NewStatus switch
        {
            DisputeStatus.UnderReview => (
                $"Dispute {domainEvent.Reference} is under review",
                "A disputes analyst is now reviewing your claim. We'll let you know as soon as there is an outcome."),
            DisputeStatus.Resolved => (
                $"Dispute {domainEvent.Reference} resolved in your favour",
                domainEvent.Note),
            DisputeStatus.Rejected => (
                $"Dispute {domainEvent.Reference} was declined",
                domainEvent.Note),
            DisputeStatus.Withdrawn => (
                $"Dispute {domainEvent.Reference} withdrawn",
                "Your dispute has been withdrawn as requested. No further action will be taken."),
            _ => null,
        };

        if (content is { } notification)
        {
            db.Notifications.Add(Notification.Create(
                domainEvent.CustomerId, notification.Title, notification.Message, domainEvent.DisputeId, domainEvent.OccurredAt));
        }

        return Task.CompletedTask;
    }
}
