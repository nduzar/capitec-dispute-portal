using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DisputePortal.Application.Disputes;

public sealed partial class CreateDisputeHandler(
    IApplicationDbContext db,
    DisputeDetailsReader detailsReader,
    TimeProvider timeProvider,
    ILogger<CreateDisputeHandler> logger)
{
    public async Task<Result<DisputeDetailsDto>> HandleAsync(Guid customerId, CreateDisputeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Ownership is part of the lookup: another customer's transaction is indistinguishable from a missing one.
        var transaction = await db.Transactions
            .Where(t => t.Id == request.TransactionId &&
                        db.Accounts.Any(a => a.Id == t.AccountId && a.CustomerId == customerId))
            .SingleOrDefaultAsync(cancellationToken);

        if (transaction is null)
        {
            return TransactionErrors.NotFound;
        }

        var hasBlockingDispute = await HasBlockingDisputeAsync(transaction.Id, cancellationToken);
        var now = timeProvider.GetUtcNow();

        var opened = Dispute.Open(
            transaction,
            customerId,
            request.Reason,
            request.Description,
            DisputeReference.Generate(now),
            hasBlockingDispute,
            now);

        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var dispute = opened.Value;
        db.Disputes.Add(dispute);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent request won the race; the filtered unique index is the final guard.
            if (await HasBlockingDisputeAsync(transaction.Id, cancellationToken))
            {
                return DisputeErrors.AlreadyDisputed;
            }

            throw;
        }

        LogDisputeOpened(logger, dispute.Reference, dispute.Id, transaction.Id, dispute.Reason);

        var details = await detailsReader.GetAsync(customerId, dispute.Id, cancellationToken);
        return details!;
    }

    private Task<bool> HasBlockingDisputeAsync(Guid transactionId, CancellationToken cancellationToken) =>
        db.Disputes
            .AsNoTracking()
            .AnyAsync(d => d.TransactionId == transactionId && d.Status != DisputeStatus.Withdrawn, cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dispute {Reference} ({DisputeId}) opened for transaction {TransactionId} with reason {Reason}")]
    private static partial void LogDisputeOpened(ILogger logger, string reference, Guid disputeId, Guid transactionId, DisputeReason reason);
}
