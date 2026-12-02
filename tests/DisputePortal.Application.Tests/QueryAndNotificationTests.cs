using DisputePortal.Application.Auth;
using DisputePortal.Application.Common;
using DisputePortal.Application.Disputes;
using DisputePortal.Application.Notifications;
using DisputePortal.Application.Transactions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Tests;

public sealed class GetTransactionsTests : IAsyncLifetime
{
    private TestHarness _harness = null!;

    public async ValueTask InitializeAsync() => _harness = await TestHarness.CreateAsync();

    public ValueTask DisposeAsync() => _harness.DisposeAsync();

    [Fact]
    public async Task Returns_only_the_customers_own_transactions_newest_first()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var (_, otherAccountId) = await _harness.AddCustomerAsync();
        var older = await _harness.AddTransactionAsync(accountId, at: TestHarness.Start.AddDays(-10));
        var newer = await _harness.AddTransactionAsync(accountId, at: TestHarness.Start.AddDays(-1));
        await _harness.AddTransactionAsync(otherAccountId);

        var page = await ListAsync(customerId, new TransactionQuery());

        page.TotalCount.ShouldBe(2);
        page.Items.Select(t => t.Id).ShouldBe(new[] { newer.Id, older.Id });
    }

    [Fact]
    public async Task Search_treats_sql_wildcards_in_user_input_literally()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        await _harness.AddTransactionAsync(accountId, merchant: "50% Off Outlet");
        await _harness.AddTransactionAsync(accountId, merchant: "5000 Hardware");

        var page = await ListAsync(customerId, new TransactionQuery(Search: "50%"));

        page.Items.ShouldHaveSingleItem().MerchantName.ShouldBe("50% Off Outlet");
    }

    [Fact]
    public async Task Each_transaction_states_whether_and_why_it_can_be_disputed()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var settled = await _harness.AddTransactionAsync(accountId);
        var pending = await _harness.AddTransactionAsync(accountId, status: TransactionStatus.Pending);
        var old = await _harness.AddTransactionAsync(accountId, at: TestHarness.Start.AddDays(-200));

        var items = (await ListAsync(customerId, new TransactionQuery())).Items.ToDictionary(t => t.Id);

        items[settled.Id].CanDispute.ShouldBeTrue();
        items[settled.Id].DisputeBlockedReason.ShouldBeNull();
        items[pending.Id].CanDispute.ShouldBeFalse();
        items[pending.Id].DisputeBlockedReason.ShouldBe(DisputeErrors.TransactionPending.Message);
        items[old.Id].CanDispute.ShouldBeFalse();
    }

    [Fact]
    public async Task Disputed_filter_and_paging_work_together()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transactions = new List<Transaction>();
        for (var i = 0; i < 5; i++)
        {
            transactions.Add(await _harness.AddTransactionAsync(accountId, at: TestHarness.Start.AddDays(-i - 1)));
        }

        await _harness.RunAsync<CreateDisputeHandler, bool>(async h => (await h.HandleAsync(
            customerId, new CreateDisputeRequest(transactions[0].Id, DisputeReason.Other, "Not a purchase I recognise."), CancellationToken.None)).IsSuccess);

        var disputed = await ListAsync(customerId, new TransactionQuery(Disputed: true));
        var undisputedPage = await ListAsync(customerId, new TransactionQuery(Disputed: false, Page: 2, PageSize: 3));

        var only = disputed.Items.ShouldHaveSingleItem();
        only.Dispute.ShouldNotBeNull().Status.ShouldBe(DisputeStatus.Submitted);
        only.CanDispute.ShouldBeFalse();
        undisputedPage.TotalCount.ShouldBe(4);
        undisputedPage.TotalPages.ShouldBe(2);
        undisputedPage.Items.Count.ShouldBe(1);
    }

    private Task<PagedResult<TransactionDto>> ListAsync(Guid customerId, TransactionQuery query) =>
        _harness.RunAsync<GetTransactionsHandler, PagedResult<TransactionDto>>(h => h.HandleAsync(customerId, query, CancellationToken.None));
}

public sealed class NotificationDispatchTests : IAsyncLifetime
{
    private TestHarness _harness = null!;

    public async ValueTask InitializeAsync() => _harness = await TestHarness.CreateAsync();

    public ValueTask DisposeAsync() => _harness.DisposeAsync();

    [Fact]
    public async Task Pending_notifications_are_delivered_exactly_once()
    {
        var customerId = await SeedNotificationAsync();

        (await DispatchAsync()).ShouldBe(1);
        (await DispatchAsync()).ShouldBe(0);

        var message = _harness.Channel.Sent.ShouldHaveSingleItem();
        message.Subject.ShouldBe("Dispute received");
        var stored = await _harness.QueryAsync(db => db.Notifications.SingleAsync(n => n.CustomerId == customerId));
        stored.DeliveryStatus.ShouldBe(NotificationDeliveryStatus.Sent);
        stored.DeliveredAt.ShouldBe(TestHarness.Start);
    }

    [Fact]
    public async Task Failed_deliveries_are_retried_then_parked_after_the_maximum_attempts()
    {
        await SeedNotificationAsync();
        _harness.Channel.FailEverySend = true;

        for (var attempt = 0; attempt < Notification.MaxDeliveryAttempts; attempt++)
        {
            (await DispatchAsync()).ShouldBe(1);
        }

        (await DispatchAsync()).ShouldBe(0);
        var stored = await _harness.QueryAsync(db => db.Notifications.SingleAsync());
        stored.DeliveryStatus.ShouldBe(NotificationDeliveryStatus.Failed);
        stored.LastDeliveryError.ShouldBe("Simulated provider outage");
    }

    [Fact]
    public async Task Feed_reports_unread_count_and_mark_all_read_clears_it()
    {
        var customerId = await SeedNotificationAsync();
        await SeedNotificationAsync(customerId);

        var before = await _harness.RunAsync<GetNotificationsHandler, NotificationFeedDto>(h => h.HandleAsync(customerId, CancellationToken.None));
        await _harness.RunAsync<MarkAllNotificationsReadHandler, int>(h => h.HandleAsync(customerId, CancellationToken.None));
        var after = await _harness.RunAsync<GetNotificationsHandler, NotificationFeedDto>(h => h.HandleAsync(customerId, CancellationToken.None));

        before.UnreadCount.ShouldBe(2);
        after.UnreadCount.ShouldBe(0);
        after.Items.ShouldAllBe(n => n.IsRead);
    }

    private async Task<Guid> SeedNotificationAsync(Guid? customerId = null)
    {
        var id = customerId ?? (await _harness.AddCustomerAsync()).CustomerId;
        await _harness.QueryAsync(async db =>
        {
            db.Notifications.Add(Notification.Create(id, "Dispute received", "We've received your dispute.", null, TestHarness.Start));
            return await db.SaveChangesAsync();
        });
        return id;
    }

    private Task<int> DispatchAsync() =>
        _harness.RunAsync<NotificationDispatchService, int>(s => s.DispatchPendingAsync(CancellationToken.None));
}

public sealed class LoginTests : IAsyncLifetime
{
    private TestHarness _harness = null!;

    public async ValueTask InitializeAsync() => _harness = await TestHarness.CreateAsync();

    public ValueTask DisposeAsync() => _harness.DisposeAsync();

    [Fact]
    public async Task Valid_credentials_return_the_profile_regardless_of_email_casing()
    {
        var (customerId, _) = await _harness.AddCustomerAsync("lerato@example.com", "Correct-Horse-1");

        var result = await LoginAsync("  Lerato@Example.COM ", "Correct-Horse-1");

        result.Value.Id.ShouldBe(customerId);
    }

    [Theory]
    [InlineData("lerato@example.com", "wrong-password")]
    [InlineData("nobody@example.com", "Correct-Horse-1")]
    public async Task Wrong_password_and_unknown_user_fail_identically(string email, string password)
    {
        await _harness.AddCustomerAsync("lerato@example.com", "Correct-Horse-1");

        var result = await LoginAsync(email, password);

        result.Error.ShouldBe(AuthErrors.InvalidCredentials);
    }

    private Task<Result<CustomerProfileDto>> LoginAsync(string email, string password) =>
        _harness.RunAsync<LoginHandler, Result<CustomerProfileDto>>(h => h.HandleAsync(new LoginRequest(email, password), CancellationToken.None));
}
