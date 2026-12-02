using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DisputePortal.Application.Disputes.Processing;

/// <summary>
/// Simulates the bank's disputes back-office: picks up submitted disputes, reviews them and reaches a
/// decision using <see cref="DisputeAdjudicationPolicy"/>. Successful disputes are refunded with a
/// compensating credit transaction. Each dispute is processed in its own unit of work so one conflict
/// (e.g. the customer withdrawing at the same moment) never blocks the rest of the batch.
/// </summary>
public sealed partial class DisputeAdjudicationService(
    IApplicationDbContext db,
    TimeProvider timeProvider,
    IOptions<DisputeProcessingOptions> options,
    ILogger<DisputeAdjudicationService> logger)
{
    private readonly DisputeProcessingOptions _settings = options.Value;

    public async Task<int> ProcessDueDisputesAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var reviewCutoff = now - _settings.ReviewAfter;
        var decisionCutoff = now - _settings.DecisionAfter;

        var dueIds = await db.Disputes
            .AsNoTracking()
            .Where(d =>
                (d.Status == DisputeStatus.Submitted && d.LastUpdatedAt <= reviewCutoff) ||
                (d.Status == DisputeStatus.UnderReview && d.LastUpdatedAt <= decisionCutoff))
            .OrderBy(d => d.LastUpdatedAt)
            .Select(d => d.Id)
            .Take(_settings.BatchSize)
            .ToListAsync(cancellationToken);

        var processed = 0;
        foreach (var disputeId in dueIds)
        {
            if (await TryAdvanceAsync(disputeId, now, cancellationToken))
            {
                processed++;
            }
        }

        return processed;
    }

    private async Task<bool> TryAdvanceAsync(Guid disputeId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        try
        {
            var dispute = await db.Disputes.SingleOrDefaultAsync(d => d.Id == disputeId, cancellationToken);
            if (dispute is null)
            {
                return false;
            }

            Result outcome = dispute.Status switch
            {
                DisputeStatus.Submitted => dispute.StartReview(now),
                DisputeStatus.UnderReview => await DecideAsync(dispute, now, cancellationToken),
                _ => DisputeErrors.InvalidTransition(dispute.Status, dispute.Status),
            };

            if (outcome.IsFailure)
            {
                LogTransitionSkipped(logger, dispute.Reference, outcome.Error.Code);
                return false;
            }

            await db.SaveChangesAsync(cancellationToken);
            LogDisputeAdvanced(logger, dispute.Reference, dispute.Status);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            LogConcurrencyConflict(logger, disputeId);
            return false;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private async Task<Result> DecideAsync(Dispute dispute, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var transaction = await db.Transactions.SingleAsync(t => t.Id == dispute.TransactionId, cancellationToken);

        var duplicateFound = dispute.Reason == DisputeReason.DuplicateCharge &&
                             await HasMatchingDuplicateChargeAsync(transaction, cancellationToken);

        var decision = DisputeAdjudicationPolicy.Decide(
            dispute.Reason, dispute.Amount, duplicateFound, _settings.FastTrackRefundLimit);

        if (!decision.InCustomerFavour)
        {
            return dispute.Reject(decision.Note, now);
        }

        var account = await db.Accounts.SingleAsync(a => a.Id == transaction.AccountId, cancellationToken);
        var refund = Transaction.DisputeRefund(account.Id, dispute, transaction.MerchantName, now);

        var resolved = dispute.Resolve(decision.Note, refund.Id, now);
        if (resolved.IsSuccess)
        {
            db.Transactions.Add(refund);
            account.Credit(refund.Amount);
        }

        return resolved;
    }

    private Task<bool> HasMatchingDuplicateChargeAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        var windowStart = transaction.TransactionDate.AddDays(-3);
        var windowEnd = transaction.TransactionDate.AddDays(3);
        var accountId = transaction.AccountId;
        var merchant = transaction.MerchantName;
        var amount = transaction.Amount;
        var id = transaction.Id;

        return db.Transactions.AnyAsync(
            t => t.Id != id &&
                 t.AccountId == accountId &&
                 t.Direction == TransactionDirection.Debit &&
                 t.MerchantName == merchant &&
                 t.Amount == amount &&
                 t.TransactionDate >= windowStart &&
                 t.TransactionDate <= windowEnd,
            cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Dispute {Reference} moved to {Status} by the disputes back-office")]
    private static partial void LogDisputeAdvanced(ILogger logger, string reference, DisputeStatus status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipped dispute {Reference}: {ErrorCode}")]
    private static partial void LogTransitionSkipped(ILogger logger, string reference, string errorCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dispute {DisputeId} changed concurrently; it will be retried on the next run")]
    private static partial void LogConcurrencyConflict(ILogger logger, Guid disputeId);
}
