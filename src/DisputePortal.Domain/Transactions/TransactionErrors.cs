using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Transactions;

public static class TransactionErrors
{
    // Deliberately identical for "does not exist" and "belongs to someone else" so ids cannot be probed.
    public static readonly Error NotFound = Error.NotFound("transaction.not_found", "Transaction not found.");
}
