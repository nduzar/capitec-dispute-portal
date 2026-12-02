using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Disputes;

public static class DisputeErrors
{
    public static readonly Error NotFound =
        Error.NotFound("dispute.not_found", "Dispute not found.");

    public static readonly Error AlreadyDisputed =
        Error.Conflict("dispute.already_exists", "This transaction already has a dispute. You can track its progress on the Disputes page.");

    public static readonly Error TransactionIsCredit =
        Error.BusinessRule("dispute.transaction_is_credit", "Only money-out (debit) transactions can be disputed.");

    public static readonly Error TransactionPending =
        Error.BusinessRule("dispute.transaction_pending", "This transaction is still pending. You can dispute it once it has cleared.");

    public static readonly Error InvalidReason =
        Error.Validation("dispute.invalid_reason", "Please choose a valid reason for the dispute.");

    public static readonly Error ConcurrentModification =
        Error.Conflict("dispute.concurrent_modification", "This dispute was updated while you were viewing it. Please refresh and try again.");

    public static Error OutsideDisputeWindow(int days) =>
        Error.BusinessRule("dispute.outside_window", $"Transactions can only be disputed within {days} days of the transaction date.");

    public static Error DescriptionLength(int min, int max) =>
        Error.Validation("dispute.description_length", $"Please describe the problem in {min} to {max} characters.");

    public static Error InvalidTransition(DisputeStatus from, DisputeStatus to) =>
        Error.Conflict("dispute.invalid_transition", $"A dispute cannot move from {from} to {to}.");

    public static Error CannotWithdraw(DisputeStatus status) =>
        Error.Conflict("dispute.cannot_withdraw", $"This dispute is {status} and can no longer be withdrawn.");
}
