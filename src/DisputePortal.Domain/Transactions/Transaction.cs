using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;

namespace DisputePortal.Domain.Transactions;

/// <summary>
/// An immutable ledger entry. Transactions are never edited; corrections (such as dispute refunds)
/// are recorded as new, compensating transactions so the history stays auditable.
/// </summary>
public sealed class Transaction : Entity
{
    private Transaction()
    {
    }

    public Guid AccountId { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public string MerchantName { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public TransactionCategory Category { get; private set; }

    public TransactionChannel Channel { get; private set; }

    public TransactionDirection Direction { get; private set; }

    /// <summary>Always positive; see <see cref="Direction"/> for whether money left or entered the account.</summary>
    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = Money.DefaultCurrency;

    public TransactionStatus Status { get; private set; }

    public DateTimeOffset TransactionDate { get; private set; }

    public string? CardLast4 { get; private set; }

    public static Transaction Record(
        Guid accountId,
        string reference,
        string merchantName,
        string description,
        TransactionCategory category,
        TransactionChannel channel,
        TransactionDirection direction,
        decimal amount,
        TransactionStatus status,
        DateTimeOffset transactionDate,
        string? cardLast4 = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(merchantName);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Money.EnsureValidAmount(amount);

        if (cardLast4 is not null && (cardLast4.Length != 4 || !cardLast4.All(char.IsAsciiDigit)))
        {
            throw new ArgumentException("Card suffix must be exactly four digits.", nameof(cardLast4));
        }

        return new Transaction
        {
            AccountId = accountId,
            Reference = reference,
            MerchantName = merchantName,
            Description = description,
            Category = category,
            Channel = channel,
            Direction = direction,
            Amount = amount,
            Status = status,
            TransactionDate = transactionDate,
            CardLast4 = cardLast4,
        };
    }

    public static Transaction DisputeRefund(Guid accountId, Dispute dispute, string merchantName, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(dispute);

        return Record(
            accountId,
            reference: $"RFD-{dispute.Reference}",
            merchantName: "Dispute refund",
            description: $"Refund for dispute {dispute.Reference} ({merchantName})",
            TransactionCategory.Refunds,
            TransactionChannel.Internal,
            TransactionDirection.Credit,
            dispute.Amount,
            TransactionStatus.Posted,
            now);
    }
}
