using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using static DisputePortal.Domain.Tests.TestData;

namespace DisputePortal.Domain.Tests.Disputes;

public sealed class DisputeTests
{
    [Fact]
    public void Open_with_an_eligible_transaction_creates_a_submitted_dispute()
    {
        var transaction = Transaction(amount: 1249m);
        var customerId = Guid.NewGuid();

        var result = Dispute.Open(transaction, customerId, DisputeReason.DuplicateCharge, $"  {ValidDescription}  ", "DSP-260615-ABCDE", false, Now);

        result.IsSuccess.ShouldBeTrue();
        var dispute = result.Value;
        dispute.Status.ShouldBe(DisputeStatus.Submitted);
        dispute.CustomerId.ShouldBe(customerId);
        dispute.TransactionId.ShouldBe(transaction.Id);
        dispute.Amount.ShouldBe(1249m);
        dispute.Description.ShouldBe(ValidDescription);
        dispute.SubmittedAt.ShouldBe(Now);
        dispute.ClosedAt.ShouldBeNull();
        dispute.CanWithdraw.ShouldBeTrue();
    }

    [Fact]
    public void Open_records_the_first_history_entry_and_raises_DisputeSubmitted()
    {
        var dispute = OpenDispute();

        var entry = dispute.History.ShouldHaveSingleItem();
        entry.FromStatus.ShouldBeNull();
        entry.ToStatus.ShouldBe(DisputeStatus.Submitted);
        entry.Actor.ShouldBe(DisputeActor.Customer);

        var submitted = dispute.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<DisputeSubmitted>();
        submitted.DisputeId.ShouldBe(dispute.Id);
        submitted.Reference.ShouldBe(dispute.Reference);
    }

    [Fact]
    public void Open_rejects_a_credit_transaction()
    {
        var result = Dispute.Open(Transaction(direction: TransactionDirection.Credit), Guid.NewGuid(), DisputeReason.Other, ValidDescription, "DSP-1", false, Now);

        result.Error.ShouldBe(DisputeErrors.TransactionIsCredit);
    }

    [Fact]
    public void Open_rejects_a_pending_transaction()
    {
        var result = Dispute.Open(Transaction(status: TransactionStatus.Pending), Guid.NewGuid(), DisputeReason.Other, ValidDescription, "DSP-1", false, Now);

        result.Error.ShouldBe(DisputeErrors.TransactionPending);
    }

    [Fact]
    public void Open_rejects_a_transaction_that_already_has_an_active_dispute()
    {
        var result = Dispute.Open(Transaction(), Guid.NewGuid(), DisputeReason.Other, ValidDescription, "DSP-1", hasBlockingDispute: true, Now);

        result.Error.ShouldBe(DisputeErrors.AlreadyDisputed);
    }

    [Theory]
    [InlineData(DisputeEligibility.DisputeWindowDays, true)]
    [InlineData(DisputeEligibility.DisputeWindowDays + 0.01, false)]
    [InlineData(1, true)]
    public void Open_enforces_the_dispute_window(double daysAgo, bool expectedSuccess)
    {
        var result = Dispute.Open(Transaction(daysAgo: daysAgo), Guid.NewGuid(), DisputeReason.Other, ValidDescription, "DSP-1", false, Now);

        result.IsSuccess.ShouldBe(expectedSuccess);
        if (!expectedSuccess)
        {
            result.Error.Code.ShouldBe("dispute.outside_window");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("too short")]
    [InlineData("         padded         ")]
    public void Open_requires_a_meaningful_description(string description)
    {
        var result = Dispute.Open(Transaction(), Guid.NewGuid(), DisputeReason.Other, description, "DSP-1", false, Now);

        result.Error.Code.ShouldBe("dispute.description_length");
    }

    [Fact]
    public void Open_rejects_an_undefined_reason()
    {
        var result = Dispute.Open(Transaction(), Guid.NewGuid(), (DisputeReason)999, ValidDescription, "DSP-1", false, Now);

        result.Error.ShouldBe(DisputeErrors.InvalidReason);
    }

    [Fact]
    public void StartReview_moves_a_submitted_dispute_under_review()
    {
        var dispute = OpenDispute();
        dispute.ClearDomainEvents();
        var later = Now.AddMinutes(5);

        dispute.StartReview(later).IsSuccess.ShouldBeTrue();

        dispute.Status.ShouldBe(DisputeStatus.UnderReview);
        dispute.LastUpdatedAt.ShouldBe(later);
        dispute.History.Count.ShouldBe(2);
        var changed = dispute.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<DisputeStatusChanged>();
        changed.PreviousStatus.ShouldBe(DisputeStatus.Submitted);
        changed.NewStatus.ShouldBe(DisputeStatus.UnderReview);
    }

    [Fact]
    public void Resolve_is_not_allowed_before_review()
    {
        var dispute = OpenDispute();

        var result = dispute.Resolve("Refunded.", Guid.NewGuid(), Now);

        result.Error.Code.ShouldBe("dispute.invalid_transition");
        dispute.Status.ShouldBe(DisputeStatus.Submitted);
        dispute.History.Count.ShouldBe(1);
    }

    [Fact]
    public void Resolve_closes_the_dispute_and_links_the_refund()
    {
        var dispute = OpenDispute();
        dispute.StartReview(Now.AddMinutes(1));
        var refundId = Guid.NewGuid();
        var decidedAt = Now.AddDays(2);

        dispute.Resolve("Duplicate confirmed.", refundId, decidedAt).IsSuccess.ShouldBeTrue();

        dispute.Status.ShouldBe(DisputeStatus.Resolved);
        dispute.RefundTransactionId.ShouldBe(refundId);
        dispute.ResolutionNote.ShouldBe("Duplicate confirmed.");
        dispute.ClosedAt.ShouldBe(decidedAt);
        dispute.CanWithdraw.ShouldBeFalse();
    }

    [Fact]
    public void Reject_closes_the_dispute_with_an_explanation()
    {
        var dispute = OpenDispute();
        dispute.StartReview(Now.AddMinutes(1));

        dispute.Reject("Merchant supplied proof of delivery.", Now.AddDays(3)).IsSuccess.ShouldBeTrue();

        dispute.Status.ShouldBe(DisputeStatus.Rejected);
        dispute.ResolutionNote.ShouldBe("Merchant supplied proof of delivery.");
        dispute.RefundTransactionId.ShouldBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Withdraw_is_allowed_while_the_dispute_is_open(bool underReview)
    {
        var dispute = OpenDispute();
        if (underReview)
        {
            dispute.StartReview(Now.AddMinutes(1));
        }

        var result = dispute.Withdraw("Merchant refunded me directly.", Now.AddHours(1));

        result.IsSuccess.ShouldBeTrue();
        dispute.Status.ShouldBe(DisputeStatus.Withdrawn);
        dispute.History[^1].Actor.ShouldBe(DisputeActor.Customer);
        dispute.History[^1].Note.ShouldContain("Merchant refunded me directly.");
    }

    [Fact]
    public void Withdraw_truncates_an_overly_long_reason()
    {
        var dispute = OpenDispute();

        dispute.Withdraw(new string('x', 2_000), Now.AddHours(1));

        dispute.History[^1].Note.Length.ShouldBeLessThanOrEqualTo(Dispute.MaxNoteLength + 40);
    }

    [Fact]
    public void A_closed_dispute_cannot_be_withdrawn_or_reopened()
    {
        var dispute = OpenDispute();
        dispute.StartReview(Now.AddMinutes(1));
        dispute.Reject("Declined.", Now.AddDays(1));

        dispute.Withdraw(null, Now.AddDays(2)).Error.Code.ShouldBe("dispute.cannot_withdraw");
        dispute.StartReview(Now.AddDays(2)).Error.Code.ShouldBe("dispute.invalid_transition");
        dispute.Status.ShouldBe(DisputeStatus.Rejected);
    }

    [Fact]
    public void Every_transition_changes_the_concurrency_version()
    {
        var dispute = OpenDispute();
        var versions = new HashSet<Guid> { dispute.Version };

        dispute.StartReview(Now.AddMinutes(1));
        versions.Add(dispute.Version);
        dispute.Resolve("Refunded.", Guid.NewGuid(), Now.AddMinutes(2));
        versions.Add(dispute.Version);

        versions.Count.ShouldBe(3);
    }
}
