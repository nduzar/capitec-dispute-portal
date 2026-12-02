using DisputePortal.Application.Disputes;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Tests.Disputes;

public sealed class CreateAndWithdrawDisputeTests : IAsyncLifetime
{
    private const string Description = "I was charged twice for the same order.";
    private TestHarness _harness = null!;

    public async ValueTask InitializeAsync() => _harness = await TestHarness.CreateAsync();

    public ValueTask DisposeAsync() => _harness.DisposeAsync();

    [Fact]
    public async Task Creating_a_dispute_persists_it_and_queues_a_confirmation_in_the_same_transaction()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transaction = await _harness.AddTransactionAsync(accountId, amount: 1249m);

        var result = await CreateAsync(customerId, transaction.Id);

        result.IsSuccess.ShouldBeTrue();
        var dispute = result.Value;
        dispute.Status.ShouldBe(DisputeStatus.Submitted);
        dispute.Amount.ShouldBe(1249m);
        dispute.CanWithdraw.ShouldBeTrue();
        dispute.History.ShouldHaveSingleItem().ToStatus.ShouldBe(DisputeStatus.Submitted);
        dispute.Transaction.MerchantName.ShouldBe("Takealot.com");

        var notification = await _harness.QueryAsync(db => db.Notifications.SingleAsync());
        notification.CustomerId.ShouldBe(customerId);
        notification.DisputeId.ShouldBe(dispute.Id);
        notification.Title.ShouldContain(dispute.Reference);
        notification.Message.ShouldContain("R 1 249.00");
        notification.DeliveryStatus.ShouldBe(NotificationDeliveryStatus.Pending);
    }

    [Fact]
    public async Task Another_customers_transaction_is_reported_as_not_found()
    {
        var (_, victimAccountId) = await _harness.AddCustomerAsync();
        var (attackerId, _) = await _harness.AddCustomerAsync();
        var victimTransaction = await _harness.AddTransactionAsync(victimAccountId);

        var result = await CreateAsync(attackerId, victimTransaction.Id);

        result.Error.ShouldBe(TransactionErrors.NotFound);
        (await _harness.QueryAsync(db => db.Disputes.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task A_transaction_cannot_have_two_active_disputes()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transaction = await _harness.AddTransactionAsync(accountId);
        (await CreateAsync(customerId, transaction.Id)).IsSuccess.ShouldBeTrue();

        var second = await CreateAsync(customerId, transaction.Id);

        second.Error.ShouldBe(DisputeErrors.AlreadyDisputed);
        second.Error.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public async Task A_transaction_can_be_disputed_again_after_the_previous_dispute_was_withdrawn()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transaction = await _harness.AddTransactionAsync(accountId);
        var first = (await CreateAsync(customerId, transaction.Id)).Value;
        (await WithdrawAsync(customerId, first.Id)).IsSuccess.ShouldBeTrue();

        var second = await CreateAsync(customerId, transaction.Id);

        second.IsSuccess.ShouldBeTrue();
        second.Value.Id.ShouldNotBe(first.Id);
    }

    [Fact]
    public async Task Credits_cannot_be_disputed()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var salary = await _harness.AddTransactionAsync(accountId, merchant: "Employer", direction: TransactionDirection.Credit);

        var result = await CreateAsync(customerId, salary.Id);

        result.Error.ShouldBe(DisputeErrors.TransactionIsCredit);
        result.Error.Type.ShouldBe(ErrorType.BusinessRule);
    }

    [Fact]
    public async Task Withdrawing_closes_the_dispute_records_history_and_notifies_the_customer()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transaction = await _harness.AddTransactionAsync(accountId);
        var dispute = (await CreateAsync(customerId, transaction.Id)).Value;
        _harness.Time.Advance(TimeSpan.FromMinutes(10));

        var result = await WithdrawAsync(customerId, dispute.Id, "Merchant refunded me directly.");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe(DisputeStatus.Withdrawn);
        result.Value.CanWithdraw.ShouldBeFalse();
        result.Value.ClosedAt.ShouldBe(_harness.Time.GetUtcNow());
        result.Value.History.Select(h => h.ToStatus).ShouldBe(new[] { DisputeStatus.Submitted, DisputeStatus.Withdrawn });
        (await _harness.QueryAsync(db => db.Notifications.CountAsync())).ShouldBe(2);
    }

    [Fact]
    public async Task Customers_cannot_withdraw_someone_elses_dispute()
    {
        var (ownerId, accountId) = await _harness.AddCustomerAsync();
        var (otherId, _) = await _harness.AddCustomerAsync();
        var dispute = (await CreateAsync(ownerId, (await _harness.AddTransactionAsync(accountId)).Id)).Value;

        var result = await WithdrawAsync(otherId, dispute.Id);

        result.Error.ShouldBe(DisputeErrors.NotFound);
    }

    [Fact]
    public async Task A_withdrawn_dispute_cannot_be_withdrawn_again()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var dispute = (await CreateAsync(customerId, (await _harness.AddTransactionAsync(accountId)).Id)).Value;
        await WithdrawAsync(customerId, dispute.Id);

        var result = await WithdrawAsync(customerId, dispute.Id);

        result.Error.Code.ShouldBe("dispute.cannot_withdraw");
    }

    private Task<Result<DisputeDetailsDto>> CreateAsync(Guid customerId, Guid transactionId) =>
        _harness.RunAsync<CreateDisputeHandler, Result<DisputeDetailsDto>>(handler =>
            handler.HandleAsync(customerId, new CreateDisputeRequest(transactionId, DisputeReason.DuplicateCharge, Description), CancellationToken.None));

    private Task<Result<DisputeDetailsDto>> WithdrawAsync(Guid customerId, Guid disputeId, string? reason = null) =>
        _harness.RunAsync<WithdrawDisputeHandler, Result<DisputeDetailsDto>>(handler =>
            handler.HandleAsync(customerId, disputeId, new WithdrawDisputeRequest(reason), CancellationToken.None));
}
