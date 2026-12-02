using DisputePortal.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Disputes;

public sealed class DisputeDetailsReader(IApplicationDbContext db)
{
    public async Task<DisputeDetailsDto?> GetAsync(Guid customerId, Guid disputeId, CancellationToken cancellationToken)
    {
        var row = await (
                from dispute in db.Disputes.AsNoTracking()
                join transaction in db.Transactions.AsNoTracking() on dispute.TransactionId equals transaction.Id
                join account in db.Accounts.AsNoTracking() on transaction.AccountId equals account.Id
                where dispute.Id == disputeId && dispute.CustomerId == customerId
                select new { Dispute = dispute, Transaction = transaction, AccountName = account.Name })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var history = await db.Disputes
            .AsNoTracking()
            .Where(d => d.Id == disputeId)
            .SelectMany(d => d.History)
            .OrderBy(h => h.OccurredAt)
            .ThenBy(h => h.Id)
            .Select(h => new DisputeHistoryEntryDto(h.Id, h.FromStatus, h.ToStatus, h.Actor, h.Note, h.OccurredAt))
            .ToListAsync(cancellationToken);

        var model = row.Dispute;
        var tx = row.Transaction;

        return new DisputeDetailsDto(
            model.Id,
            model.Reference,
            model.Status,
            model.Reason,
            DisputeReasonCatalogue.LabelFor(model.Reason),
            model.Description,
            model.Amount,
            model.Currency,
            model.SubmittedAt,
            model.LastUpdatedAt,
            model.ClosedAt,
            model.ResolutionNote,
            model.RefundTransactionId,
            model.CanWithdraw,
            new DisputedTransactionDto(
                tx.Id, tx.Reference, tx.MerchantName, tx.Description, tx.Category, tx.Channel, tx.TransactionDate, row.AccountName, tx.CardLast4),
            history);
    }
}
