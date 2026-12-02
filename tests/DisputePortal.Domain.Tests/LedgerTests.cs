using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using static DisputePortal.Domain.Tests.TestData;

namespace DisputePortal.Domain.Tests;

public sealed class TransactionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10.001)]
    public void Record_rejects_invalid_amounts(double amount) =>
        Should.Throw<ArgumentOutOfRangeException>(() => Transaction(amount: (decimal)amount));

    [Theory]
    [InlineData("12")]
    [InlineData("12a4")]
    public void Record_rejects_a_malformed_card_suffix(string cardLast4) =>
        Should.Throw<ArgumentException>(() => Domain.Transactions.Transaction.Record(
            Guid.NewGuid(), "REF1", "Shop", "Shop purchase", TransactionCategory.Shopping, TransactionChannel.Card,
            TransactionDirection.Debit, 10m, TransactionStatus.Posted, Now, cardLast4));

    [Fact]
    public void DisputeRefund_is_a_posted_credit_for_the_disputed_amount()
    {
        var original = Transaction(amount: 1249m);
        var dispute = OpenDispute(original);

        var refund = Domain.Transactions.Transaction.DisputeRefund(original.AccountId, dispute, original.MerchantName, Now.AddDays(3));

        refund.Direction.ShouldBe(TransactionDirection.Credit);
        refund.Status.ShouldBe(TransactionStatus.Posted);
        refund.Amount.ShouldBe(1249m);
        refund.Reference.ShouldBe($"RFD-{dispute.Reference}");
        refund.Description.ShouldContain(dispute.Reference);
    }
}

public sealed class AccountTests
{
    [Fact]
    public void Credits_and_debits_adjust_the_balance()
    {
        var account = Account.Open(Guid.NewGuid(), "10523344881", "Everyday", AccountType.Transactional, 100m);

        account.Credit(50.25m);
        account.Debit(20m);

        account.Balance.ShouldBe(130.25m);
        account.MaskedAccountNumber.ShouldBe("•••• 4881");
    }
}

public sealed class NotificationTests
{
    [Fact]
    public void Delivery_is_retried_until_the_maximum_number_of_attempts()
    {
        var notification = Notification.Create(Guid.NewGuid(), "Title", "Message", null, Now);

        for (var attempt = 1; attempt < Notification.MaxDeliveryAttempts; attempt++)
        {
            notification.RecordDeliveryFailure("SMTP timeout");
            notification.DeliveryStatus.ShouldBe(NotificationDeliveryStatus.Pending);
        }

        notification.RecordDeliveryFailure("SMTP timeout");

        notification.DeliveryStatus.ShouldBe(NotificationDeliveryStatus.Failed);
        notification.DeliveryAttempts.ShouldBe(Notification.MaxDeliveryAttempts);
        notification.LastDeliveryError.ShouldBe("SMTP timeout");
    }

    [Fact]
    public void MarkRead_keeps_the_first_read_time()
    {
        var notification = Notification.Create(Guid.NewGuid(), "Title", "Message", null, Now);

        notification.MarkRead(Now.AddMinutes(1));
        notification.MarkRead(Now.AddMinutes(9));

        notification.ReadAt.ShouldBe(Now.AddMinutes(1));
        notification.IsRead.ShouldBeTrue();
    }
}
