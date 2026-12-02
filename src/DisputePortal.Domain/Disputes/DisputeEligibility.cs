using DisputePortal.Domain.Common;
using DisputePortal.Domain.Transactions;

namespace DisputePortal.Domain.Disputes;

/// <summary>
/// Single source of truth for "can this transaction be disputed?". The API evaluates it for every
/// transaction it returns so the UI never re-implements (and drifts from) these rules.
/// </summary>
public static class DisputeEligibility
{
    public const int DisputeWindowDays = 120;

    public static Result Evaluate(
        TransactionDirection direction,
        TransactionStatus status,
        DateTimeOffset transactionDate,
        bool hasBlockingDispute,
        DateTimeOffset now)
    {
        if (hasBlockingDispute)
        {
            return DisputeErrors.AlreadyDisputed;
        }

        if (direction != TransactionDirection.Debit)
        {
            return DisputeErrors.TransactionIsCredit;
        }

        if (status == TransactionStatus.Pending)
        {
            return DisputeErrors.TransactionPending;
        }

        if (now - transactionDate > TimeSpan.FromDays(DisputeWindowDays))
        {
            return DisputeErrors.OutsideDisputeWindow(DisputeWindowDays);
        }

        return Result.Success();
    }

    public static Result Evaluate(Transaction transaction, bool hasBlockingDispute, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        return Evaluate(transaction.Direction, transaction.Status, transaction.TransactionDate, hasBlockingDispute, now);
    }
}
