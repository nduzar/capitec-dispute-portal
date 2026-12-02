using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Customers;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace DisputePortal.Application.Abstractions;

/// <summary>
/// Unit of work over the persistence model. Use cases query it with LINQ directly; a repository layer
/// on top of EF Core would only re-implement <see cref="DbSet{TEntity}"/> (see docs/adr/0003).
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Customer> Customers { get; }

    DbSet<Account> Accounts { get; }

    DbSet<Transaction> Transactions { get; }

    DbSet<Dispute> Disputes { get; }

    DbSet<Notification> Notifications { get; }

    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
