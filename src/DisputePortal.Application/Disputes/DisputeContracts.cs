using DisputePortal.Application.Common;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using FluentValidation;

namespace DisputePortal.Application.Disputes;

public enum DisputeStatusFilter
{
    All = 0,
    Open = 1,
    Closed = 2,
}

public sealed record DisputeQuery(DisputeStatusFilter Status = DisputeStatusFilter.All, int Page = 1, int PageSize = Paging.DefaultPageSize);

public sealed record CreateDisputeRequest(Guid TransactionId, DisputeReason Reason, string Description);

public sealed record WithdrawDisputeRequest(string? Reason);

public sealed record DisputeReasonDto(DisputeReason Code, string Label, string Description);

public sealed record DisputeListItemDto(
    Guid Id,
    string Reference,
    DisputeStatus Status,
    DisputeReason Reason,
    string ReasonLabel,
    decimal Amount,
    string Currency,
    DateTimeOffset SubmittedAt,
    DateTimeOffset LastUpdatedAt,
    DateTimeOffset? ClosedAt,
    Guid TransactionId,
    string MerchantName,
    DateTimeOffset TransactionDate);

public sealed record DisputedTransactionDto(
    Guid Id,
    string Reference,
    string MerchantName,
    string Description,
    TransactionCategory Category,
    TransactionChannel Channel,
    DateTimeOffset TransactionDate,
    string AccountName,
    string? CardLast4);

public sealed record DisputeHistoryEntryDto(
    Guid Id,
    DisputeStatus? FromStatus,
    DisputeStatus ToStatus,
    DisputeActor Actor,
    string Note,
    DateTimeOffset OccurredAt);

public sealed record DisputeDetailsDto(
    Guid Id,
    string Reference,
    DisputeStatus Status,
    DisputeReason Reason,
    string ReasonLabel,
    string Description,
    decimal Amount,
    string Currency,
    DateTimeOffset SubmittedAt,
    DateTimeOffset LastUpdatedAt,
    DateTimeOffset? ClosedAt,
    string? ResolutionNote,
    Guid? RefundTransactionId,
    bool CanWithdraw,
    DisputedTransactionDto Transaction,
    IReadOnlyList<DisputeHistoryEntryDto> History);

public sealed record DisputeSummaryDto(int Open, int Resolved, int Rejected, int Withdrawn, int Total, decimal TotalRefunded, string Currency);

public static class DisputeReasonCatalogue
{
    public static IReadOnlyList<DisputeReasonDto> All { get; } =
    [
        new(DisputeReason.UnauthorisedTransaction, "I didn't make this transaction",
            "You don't recognise this transaction and believe your card or account was used without your permission."),
        new(DisputeReason.DuplicateCharge, "I was charged more than once",
            "The same purchase appears on your account more than once."),
        new(DisputeReason.IncorrectAmount, "The amount is wrong",
            "You were charged a different amount from what you agreed to pay."),
        new(DisputeReason.GoodsOrServicesNotReceived, "I didn't receive what I paid for",
            "You paid, but the goods or services were never delivered."),
        new(DisputeReason.CancelledSubscription, "I cancelled this subscription",
            "You were charged for a subscription or debit order after cancelling it."),
        new(DisputeReason.Other, "Something else",
            "Tell us what went wrong in your own words."),
    ];

    public static string LabelFor(DisputeReason reason) =>
        All.FirstOrDefault(r => r.Code == reason)?.Label ?? reason.ToString();
}

public sealed class DisputeQueryValidator : AbstractValidator<DisputeQuery>
{
    public DisputeQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

public sealed class CreateDisputeRequestValidator : AbstractValidator<CreateDisputeRequest>
{
    public CreateDisputeRequestValidator()
    {
        RuleFor(x => x.TransactionId).NotEmpty();
        RuleFor(x => x.Reason).IsInEnum().WithMessage("Please choose a reason for the dispute.");
        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Please describe what went wrong.")
            .Must(d => d.Trim().Length >= Dispute.MinDescriptionLength)
                .WithMessage($"Please give us a little more detail (at least {Dispute.MinDescriptionLength} characters).")
            .MaximumLength(Dispute.MaxDescriptionLength);
    }
}

public sealed class WithdrawDisputeRequestValidator : AbstractValidator<WithdrawDisputeRequest>
{
    public WithdrawDisputeRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(Dispute.MaxNoteLength);
    }
}
