using System.Collections.Concurrent;
using System.Reflection;
using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace DisputePortal.Infrastructure.Events;

/// <summary>
/// Resolves every <see cref="IDomainEventHandler{TEvent}"/> for an event from the current DI scope,
/// so handlers share the request's <c>DbContext</c> (and therefore its transaction).
/// </summary>
public sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, (Type HandlerType, MethodInfo Handle)> HandlerCache = new();

    public async Task DispatchAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var (handlerType, handle) = HandlerCache.GetOrAdd(domainEvent.GetType(), static eventType =>
        {
            var type = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
            return (type, type.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!);
        });

        foreach (var handler in serviceProvider.GetServices(handlerType))
        {
            await (Task)handle.Invoke(handler, BindingFlags.DoNotWrapExceptions, binder: null, [domainEvent, cancellationToken], culture: null)!;
        }
    }
}
