using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;

namespace DisputePortal.Domain.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);

    public const string ValidDescription = "I was charged twice for the same order.";

    public static Transaction Transaction(
        TransactionDirection direction = TransactionDirection.Debit,
        TransactionStatus status = TransactionStatus.Posted,
        double daysAgo = 5,
        decimal amount = 499.99m,
        string merchant = "Takealot.com") =>
        Domain.Transactions.Transaction.Record(
            Guid.NewGuid(),
            $"T{Guid.NewGuid():N}"[..16],
            merchant,
            $"{merchant} online purchase",
            TransactionCategory.Shopping,
            TransactionChannel.Online,
            direction,
            amount,
            status,
            Now.AddDays(-daysAgo),
            "1234");

    public static Dispute OpenDispute(Transaction? transaction = null, DisputeReason reason = DisputeReason.DuplicateCharge) =>
        Dispute.Open(transaction ?? Transaction(), Guid.NewGuid(), reason, ValidDescription, "DSP-260615-ABCDE", hasBlockingDispute: false, Now).Value;
}
