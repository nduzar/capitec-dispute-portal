using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DisputePortal.Application.Disputes;

public sealed partial class WithdrawDisputeHandler(
    IApplicationDbContext db,
    DisputeDetailsReader detailsReader,
    TimeProvider timeProvider,
    ILogger<WithdrawDisputeHandler> logger)
{
    public async Task<Result<DisputeDetailsDto>> HandleAsync(
        Guid customerId, Guid disputeId, WithdrawDisputeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var dispute = await db.Disputes
            .SingleOrDefaultAsync(d => d.Id == disputeId && d.CustomerId == customerId, cancellationToken);

        if (dispute is null)
        {
            return DisputeErrors.NotFound;
        }

        var withdrawn = dispute.Withdraw(request.Reason, timeProvider.GetUtcNow());
        if (withdrawn.IsFailure)
        {
            return withdrawn.Error;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The adjudication worker (or another session) changed the dispute after we loaded it.
            return DisputeErrors.ConcurrentModification;
        }

        LogDisputeWithdrawn(logger, dispute.Reference, dispute.Id);

        var details = await detailsReader.GetAsync(customerId, dispute.Id, cancellationToken);
        return details!;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Dispute {Reference} ({DisputeId}) withdrawn by customer")]
    private static partial void LogDisputeWithdrawn(ILogger logger, string reference, Guid disputeId);
}
