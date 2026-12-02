using DisputePortal.Application.Disputes;
using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Tests.Disputes;

public sealed class DisputeAdjudicationServiceTests : IAsyncLifetime
{
    private TestHarness _harness = null!;

    public async ValueTask InitializeAsync() => _harness = await TestHarness.CreateAsync();

    public ValueTask DisposeAsync() => _harness.DisposeAsync();

    [Fact]
    public async Task A_submitted_dispute_is_picked_up_for_review_only_after_the_configured_delay()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var dispute = await OpenAsync(customerId, await _harness.AddTransactionAsync(accountId), DisputeReason.IncorrectAmount);

        (await ProcessAsync()).ShouldBe(0);
        (await StatusOf(dispute)).ShouldBe(DisputeStatus.Submitted);

        _harness.Time.Advance(TimeSpan.FromMinutes(1));

        (await ProcessAsync()).ShouldBe(1);
        (await StatusOf(dispute)).ShouldBe(DisputeStatus.UnderReview);
    }

    [Fact]
    public async Task An_upheld_dispute_is_resolved_with_a_refund_credited_to_the_account()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var transaction = await _harness.AddTransactionAsync(accountId, amount: 2899m, merchant: "PAYPAL *GLOBALTECHLTD");
        var dispute = await OpenAsync(customerId, transaction, DisputeReason.UnauthorisedTransaction);

        await AdvanceThroughReviewAndDecisionAsync();

        var details = await _harness.RunAsync<GetDisputeByIdHandler, DisputeDetailsDto>(async h =>
            (await h.HandleAsync(customerId, dispute, CancellationToken.None)).Value);
        details.Status.ShouldBe(DisputeStatus.Resolved);
        details.RefundTransactionId.ShouldNotBeNull();
        details.History.Select(h => h.ToStatus).ShouldBe(new[] { DisputeStatus.Submitted, DisputeStatus.UnderReview, DisputeStatus.Resolved });

        var refund = await _harness.QueryAsync(db => db.Transactions.SingleAsync(t => t.Id == details.RefundTransactionId));
        refund.Direction.ShouldBe(TransactionDirection.Credit);
        refund.Amount.ShouldBe(2899m);

        var balance = await _harness.QueryAsync(db => db.Accounts.Where(a => a.Id == accountId).Select(a => a.Balance).SingleAsync());
        balance.ShouldBe(10_000m + 2899m);

        var notifications = await _harness.QueryAsync(db => db.Notifications.Where(n => n.DisputeId == dispute).CountAsync());
        notifications.ShouldBe(3); // received, under review, resolved
    }

    [Fact]
    public async Task A_high_value_not_received_claim_is_declined_without_a_refund()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var dispute = await OpenAsync(customerId, await _harness.AddTransactionAsync(accountId, amount: 4599m), DisputeReason.GoodsOrServicesNotReceived);

        await AdvanceThroughReviewAndDecisionAsync();

        (await StatusOf(dispute)).ShouldBe(DisputeStatus.Rejected);
        (await _harness.QueryAsync(db => db.Transactions.CountAsync(t => t.Direction == TransactionDirection.Credit))).ShouldBe(0);
    }

    [Theory]
    [InlineData(true, DisputeStatus.Resolved)]
    [InlineData(false, DisputeStatus.Rejected)]
    public async Task A_duplicate_charge_claim_is_upheld_only_when_a_matching_charge_exists(bool hasMatchingCharge, DisputeStatus expected)
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var charge = await _harness.AddTransactionAsync(accountId, amount: 1249m, at: TestHarness.Start.AddDays(-4));
        if (hasMatchingCharge)
        {
            await _harness.AddTransactionAsync(accountId, amount: 1249m, at: TestHarness.Start.AddDays(-4).AddMinutes(2));
        }
        else
        {
            await _harness.AddTransactionAsync(accountId, amount: 1249m, at: TestHarness.Start.AddDays(-30)); // outside the window
        }

        var dispute = await OpenAsync(customerId, charge, DisputeReason.DuplicateCharge);
        await AdvanceThroughReviewAndDecisionAsync();

        (await StatusOf(dispute)).ShouldBe(expected);
    }

    [Fact]
    public async Task Withdrawn_disputes_are_left_alone()
    {
        var (customerId, accountId) = await _harness.AddCustomerAsync();
        var dispute = await OpenAsync(customerId, await _harness.AddTransactionAsync(accountId), DisputeReason.Other);
        await _harness.RunAsync<WithdrawDisputeHandler, bool>(async h =>
            (await h.HandleAsync(customerId, dispute, new WithdrawDisputeRequest(null), CancellationToken.None)).IsSuccess);

        await AdvanceThroughReviewAndDecisionAsync();

        (await StatusOf(dispute)).ShouldBe(DisputeStatus.Withdrawn);
    }

    private async Task AdvanceThroughReviewAndDecisionAsync()
    {
        _harness.Time.Advance(TimeSpan.FromMinutes(1));
        await ProcessAsync();
        _harness.Time.Advance(TimeSpan.FromMinutes(5));
        await ProcessAsync();
    }

    private Task<int> ProcessAsync() =>
        _harness.RunAsync<DisputeAdjudicationService, int>(s => s.ProcessDueDisputesAsync(CancellationToken.None));

    private Task<DisputeStatus> StatusOf(Guid disputeId) =>
        _harness.QueryAsync(db => db.Disputes.Where(d => d.Id == disputeId).Select(d => d.Status).SingleAsync());

    private Task<Guid> OpenAsync(Guid customerId, Transaction transaction, DisputeReason reason) =>
        _harness.RunAsync<CreateDisputeHandler, Guid>(async h =>
            (await h.HandleAsync(customerId, new CreateDisputeRequest(transaction.Id, reason, "Please investigate this charge."), CancellationToken.None)).Value.Id);
}
