using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Transactions;

public sealed class TransactionRow
{
    public required Transaction Transaction { get; init; }

    public required string AccountName { get; init; }
}

/// <summary>
/// Read model for transactions. Ownership is enforced here, in the query itself, so no caller can
/// accidentally return another customer's data (IDOR protection by construction).
/// </summary>
public sealed class TransactionReader(IApplicationDbContext db, TimeProvider timeProvider)
{
    public IQueryable<TransactionRow> QueryForCustomer(Guid customerId) =>
        from transaction in db.Transactions.AsNoTracking()
        join account in db.Accounts.AsNoTracking() on transaction.AccountId equals account.Id
        where account.CustomerId == customerId
        select new TransactionRow { Transaction = transaction, AccountName = account.Name };

    public async Task<IReadOnlyList<TransactionDto>> ToDtosAsync(IReadOnlyCollection<TransactionRow> rows, CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var transactionIds = rows.Select(r => r.Transaction.Id).ToList();

        // Second, set-based query instead of a correlated sub-select: portable across providers.
        var disputes = await db.Disputes
            .AsNoTracking()
            .Where(d => transactionIds.Contains(d.TransactionId))
            .Select(d => new { d.TransactionId, d.Id, d.Reference, d.Status, d.SubmittedAt })
            .ToListAsync(cancellationToken);

        var latestDisputeByTransaction = disputes
            .GroupBy(d => d.TransactionId)
            .ToDictionary(g => g.Key, g => g.MaxBy(d => d.SubmittedAt)!);

        var now = timeProvider.GetUtcNow();

        return rows.Select(row =>
        {
            var transaction = row.Transaction;
            latestDisputeByTransaction.TryGetValue(transaction.Id, out var latest);

            var hasBlockingDispute = latest is not null && latest.Status != DisputeStatus.Withdrawn;
            var eligibility = DisputeEligibility.Evaluate(transaction, hasBlockingDispute, now);

            return new TransactionDto(
                transaction.Id,
                transaction.AccountId,
                row.AccountName,
                transaction.Reference,
                transaction.MerchantName,
                transaction.Description,
                transaction.Category,
                transaction.Channel,
                transaction.Direction,
                transaction.Amount,
                transaction.Currency,
                transaction.Status,
                transaction.TransactionDate,
                transaction.CardLast4,
                latest is null ? null : new TransactionDisputeDto(latest.Id, latest.Reference, latest.Status),
                eligibility.IsSuccess,
                eligibility.IsFailure ? eligibility.Error.Message : null);
        }).ToList();
    }
}
