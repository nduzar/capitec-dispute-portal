using DisputePortal.Application.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using FluentValidation;

namespace DisputePortal.Application.Transactions;

public sealed record TransactionQuery(
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    Guid? AccountId = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Search = null,
    TransactionDirection? Direction = null,
    bool? Disputed = null);

public sealed record TransactionDisputeDto(Guid Id, string Reference, DisputeStatus Status);

public sealed record TransactionDto(
    Guid Id,
    Guid AccountId,
    string AccountName,
    string Reference,
    string MerchantName,
    string Description,
    TransactionCategory Category,
    TransactionChannel Channel,
    TransactionDirection Direction,
    decimal Amount,
    string Currency,
    TransactionStatus Status,
    DateTimeOffset TransactionDate,
    string? CardLast4,
    TransactionDisputeDto? Dispute,
    bool CanDispute,
    string? DisputeBlockedReason);

public sealed class TransactionQueryValidator : AbstractValidator<TransactionQuery>
{
    public TransactionQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Direction).IsInEnum().When(x => x.Direction.HasValue);
        RuleFor(x => x.To)
            .Must((query, to) => query.From is null || to is null || query.From <= to)
            .WithMessage("'To' must be on or after 'From'.");
    }
}
