using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Common;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Disputes;

public sealed class GetDisputesHandler(IApplicationDbContext db)
{
    public async Task<PagedResult<DisputeListItemDto>> HandleAsync(Guid customerId, DisputeQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var disputes = db.Disputes.AsNoTracking().Where(d => d.CustomerId == customerId);

        disputes = query.Status switch
        {
            DisputeStatusFilter.Open => disputes.Where(d =>
                d.Status == DisputeStatus.Submitted || d.Status == DisputeStatus.UnderReview),
            DisputeStatusFilter.Closed => disputes.Where(d =>
                d.Status == DisputeStatus.Resolved || d.Status == DisputeStatus.Rejected || d.Status == DisputeStatus.Withdrawn),
            _ => disputes,
        };

        var rows =
            from dispute in disputes
            join transaction in db.Transactions.AsNoTracking() on dispute.TransactionId equals transaction.Id
            orderby dispute.SubmittedAt descending, dispute.Reference descending
            select new { Dispute = dispute, transaction.MerchantName, transaction.TransactionDate };

        var (items, totalCount) = await rows.PageAsync(query.Page, query.PageSize, cancellationToken);

        var dtos = items
            .Select(r => new DisputeListItemDto(
                r.Dispute.Id,
                r.Dispute.Reference,
                r.Dispute.Status,
                r.Dispute.Reason,
                DisputeReasonCatalogue.LabelFor(r.Dispute.Reason),
                r.Dispute.Amount,
                r.Dispute.Currency,
                r.Dispute.SubmittedAt,
                r.Dispute.LastUpdatedAt,
                r.Dispute.ClosedAt,
                r.Dispute.TransactionId,
                r.MerchantName,
                r.TransactionDate))
            .ToList();

        return new PagedResult<DisputeListItemDto>(dtos, query.Page, query.PageSize, totalCount);
    }
}

public sealed class GetDisputeByIdHandler(DisputeDetailsReader detailsReader)
{
    public async Task<Result<DisputeDetailsDto>> HandleAsync(Guid customerId, Guid disputeId, CancellationToken cancellationToken)
    {
        var details = await detailsReader.GetAsync(customerId, disputeId, cancellationToken);
        return details is null ? DisputeErrors.NotFound : details;
    }
}

public sealed class GetDisputeSummaryHandler(IApplicationDbContext db)
{
    public async Task<DisputeSummaryDto> HandleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var disputes = await db.Disputes
            .AsNoTracking()
            .Where(d => d.CustomerId == customerId)
            .Select(d => new { d.Status, d.Amount })
            .ToListAsync(cancellationToken);

        return new DisputeSummaryDto(
            Open: disputes.Count(d => d.Status.IsOpen()),
            Resolved: disputes.Count(d => d.Status == DisputeStatus.Resolved),
            Rejected: disputes.Count(d => d.Status == DisputeStatus.Rejected),
            Withdrawn: disputes.Count(d => d.Status == DisputeStatus.Withdrawn),
            Total: disputes.Count,
            TotalRefunded: disputes.Where(d => d.Status == DisputeStatus.Resolved).Sum(d => d.Amount),
            Currency: Money.DefaultCurrency);
    }
}
