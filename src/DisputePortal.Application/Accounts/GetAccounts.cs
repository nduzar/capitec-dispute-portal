using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Application.Accounts;

public sealed record AccountDto(Guid Id, string Name, string MaskedAccountNumber, AccountType Type, decimal Balance, string Currency);

public sealed class GetAccountsHandler(IApplicationDbContext db)
{
    public async Task<IReadOnlyList<AccountDto>> HandleAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var accounts = await db.Accounts
            .AsNoTracking()
            .Where(a => a.CustomerId == customerId)
            .ToListAsync(cancellationToken);

        return accounts
            .OrderBy(a => a.Type)
            .ThenBy(a => a.Name, StringComparer.Ordinal)
            .Select(a => new AccountDto(a.Id, a.Name, a.MaskedAccountNumber, a.Type, a.Balance, a.Currency))
            .ToList();
    }
}
