namespace DisputePortal.Domain.Common;

/// <summary>
/// Consistency boundary that records domain events. Events are dispatched in the same unit of work
/// as the state change that raised them, so side effects (e.g. notifications) can never drift from state.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
