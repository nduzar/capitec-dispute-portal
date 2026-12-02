using System.Collections.Concurrent;
using DisputePortal.Application;
using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Application.Notifications;
using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Customers;
using DisputePortal.Domain.Transactions;
using DisputePortal.Infrastructure.Events;
using DisputePortal.Infrastructure.Persistence;
using DisputePortal.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace DisputePortal.Application.Tests;

/// <summary>
/// Wires the real application services to a real EF Core model on an in-memory SQLite database, with a
/// controllable clock. Use cases are exercised exactly as in production, minus HTTP.
/// </summary>
public sealed class TestHarness : IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private int _sequence;

    private TestHarness(SqliteConnection connection, ServiceProvider provider, FakeTimeProvider time, FakeNotificationChannel channel)
    {
        _connection = connection;
        _provider = provider;
        Time = time;
        Channel = channel;
    }

    public FakeTimeProvider Time { get; }

    public FakeNotificationChannel Channel { get; }

    public static async Task<TestHarness> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var time = new FakeTimeProvider(Start);
        var channel = new FakeNotificationChannel();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddSingleton<TimeProvider>(time);
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<INotificationChannel>(channel);
        services.Configure<DisputeProcessingOptions>(options =>
        {
            options.ReviewAfter = TimeSpan.FromMinutes(1);
            options.DecisionAfter = TimeSpan.FromMinutes(5);
            options.FastTrackRefundLimit = 1500m;
        });
        services.Configure<NotificationDispatchOptions>(_ => { });

        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        await using (var scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
        }

        return new TestHarness(connection, provider, time, channel);
    }

    /// <summary>Runs <paramref name="action"/> in its own DI scope (i.e. its own unit of work), like one HTTP request.</summary>
    public async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<(Guid CustomerId, Guid AccountId)> AddCustomerAsync(string? email = null, string password = "Passw0rd!")
    {
        var id = Interlocked.Increment(ref _sequence);
        var hasher = _provider.GetRequiredService<IPasswordHasher>();
        var customer = Customer.Register("Test", $"Customer{id}", email ?? $"customer{id}@example.com", hasher.Hash(password), Start);
        var account = Account.Open(customer.Id, $"9000000{id:D4}", "Everyday Account", AccountType.Transactional, 10_000m);

        await QueryAsync(async db =>
        {
            db.Customers.Add(customer);
            db.Accounts.Add(account);
            return await db.SaveChangesAsync();
        });

        return (customer.Id, account.Id);
    }

    public async Task<Transaction> AddTransactionAsync(
        Guid accountId,
        decimal amount = 499.99m,
        string merchant = "Takealot.com",
        TransactionDirection direction = TransactionDirection.Debit,
        TransactionStatus status = TransactionStatus.Posted,
        DateTimeOffset? at = null)
    {
        var id = Interlocked.Increment(ref _sequence);
        var transaction = Transaction.Record(
            accountId, $"TST{id:D8}", merchant, $"{merchant} purchase", TransactionCategory.Shopping, TransactionChannel.Online,
            direction, amount, status, at ?? Start.AddDays(-3), "1234");

        await QueryAsync(async db =>
        {
            db.Transactions.Add(transaction);
            return await db.SaveChangesAsync();
        });

        return transaction;
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

public sealed class FakeNotificationChannel : INotificationChannel
{
    public ConcurrentQueue<OutboundMessage> Sent { get; } = new();

    public bool FailEverySend { get; set; }

    public Task SendAsync(OutboundMessage message, CancellationToken cancellationToken)
    {
        if (FailEverySend)
        {
            throw new InvalidOperationException("Simulated provider outage");
        }

        Sent.Enqueue(message);
        return Task.CompletedTask;
    }
}
