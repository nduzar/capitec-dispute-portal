using DisputePortal.Domain.Common;

namespace DisputePortal.Application.Abstractions;

/// <summary>
/// Reacts to a domain event inside the same unit of work that raised it (before commit),
/// so anything the handler writes is persisted atomically with the originating change.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}

public interface IDomainEventDispatcher
{
    Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
