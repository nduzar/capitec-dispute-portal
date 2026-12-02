using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Disputes;

public sealed record DisputeSubmitted(
    Guid DisputeId,
    Guid CustomerId,
    string Reference,
    string MerchantName,
    decimal Amount,
    DateTimeOffset OccurredAt) : IDomainEvent;

public sealed record DisputeStatusChanged(
    Guid DisputeId,
    Guid CustomerId,
    string Reference,
    DisputeStatus PreviousStatus,
    DisputeStatus NewStatus,
    string Note,
    DateTimeOffset OccurredAt) : IDomainEvent;
