using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Common;
using DisputePortal.Domain.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Transactions;

public sealed class GetTransactionsHandler(IApplicationDbContext db, TransactionReader reader)
{
    public async Task<PagedResult<TransactionDto>> HandleAsync(Guid customerId, TransactionQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows = reader.QueryForCustomer(customerId);

        if (query.AccountId is { } accountId)
        {
            rows = rows.Where(r => r.Transaction.AccountId == accountId);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.ToUniversalTime();
            rows = rows.Where(r => r.Transaction.TransactionDate >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.ToUniversalTime();
            rows = rows.Where(r => r.Transaction.TransactionDate <= toUtc);
        }

        if (query.Direction is { } direction)
        {
            rows = rows.Where(r => r.Transaction.Direction == direction);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = SearchPattern.Contains(query.Search);
            rows = rows.Where(r =>
                EF.Functions.Like(r.Transaction.MerchantName, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(r.Transaction.Description, pattern, SearchPattern.EscapeCharacter) ||
                EF.Functions.Like(r.Transaction.Reference, pattern, SearchPattern.EscapeCharacter));
        }

        if (query.Disputed is { } disputed)
        {
            rows = disputed
                ? rows.Where(r => db.Disputes.Any(d => d.TransactionId == r.Transaction.Id && d.Status != DisputeStatus.Withdrawn))
                : rows.Where(r => !db.Disputes.Any(d => d.TransactionId == r.Transaction.Id && d.Status != DisputeStatus.Withdrawn));
        }

        var ordered = rows
            .OrderByDescending(r => r.Transaction.TransactionDate)
            .ThenByDescending(r => r.Transaction.Reference);

        var (items, totalCount) = await ordered.PageAsync(query.Page, query.PageSize, cancellationToken);
        var dtos = await reader.ToDtosAsync(items, cancellationToken);

        return new PagedResult<TransactionDto>(dtos, query.Page, query.PageSize, totalCount);
    }
}

public sealed class GetTransactionByIdHandler(TransactionReader reader)
{
    public async Task<Result<TransactionDto>> HandleAsync(Guid customerId, Guid transactionId, CancellationToken cancellationToken)
    {
        var row = await reader
            .QueryForCustomer(customerId)
            .Where(r => r.Transaction.Id == transactionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return TransactionErrors.NotFound;
        }

        var dtos = await reader.ToDtosAsync([row], cancellationToken);
        return dtos[0];
    }
}
