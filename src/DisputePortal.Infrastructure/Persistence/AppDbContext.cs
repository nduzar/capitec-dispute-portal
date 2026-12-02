using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Customers;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IDomainEventDispatcher domainEventDispatcher)
    : DbContext(options), IApplicationDbContext
{
    private const int MaxDispatchPasses = 10;

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Transaction> Transactions => Set<Transaction>();

    public DbSet<Dispute> Disputes => Set<Dispute>();

    public DbSet<Notification> Notifications => Set<Notification>();

    /// <summary>
    /// Dispatches domain events <em>before</em> committing so that handler side effects (notifications)
    /// are saved in the same database transaction as the change that caused them.
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await DispatchDomainEventsAsync(cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
        configurationBuilder.Properties<decimal>().HaveConversion<MinorUnitsConverter>();
    }

    private async Task DispatchDomainEventsAsync(CancellationToken cancellationToken)
    {
        // Handlers may themselves raise events, so keep draining until the model is quiet.
        for (var pass = 0; pass < MaxDispatchPasses; pass++)
        {
            var aggregates = ChangeTracker
                .Entries<AggregateRoot>()
                .Select(entry => entry.Entity)
                .Where(aggregate => aggregate.DomainEvents.Count > 0)
                .ToList();

            if (aggregates.Count == 0)
            {
                return;
            }

            var events = aggregates.SelectMany(aggregate => aggregate.DomainEvents).ToList();
            aggregates.ForEach(aggregate => aggregate.ClearDomainEvents());

            foreach (var domainEvent in events)
            {
                await domainEventDispatcher.DispatchAsync(domainEvent, cancellationToken);
            }
        }

        throw new InvalidOperationException($"Domain events were still being raised after {MaxDispatchPasses} dispatch passes.");
    }
}
