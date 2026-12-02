using DisputePortal.Domain.Common;
using DisputePortal.Domain.Transactions;

namespace DisputePortal.Domain.Disputes;

/// <summary>
/// A customer's claim that a transaction is wrong. Owns its lifecycle as an explicit state machine:
/// <code>
///   Submitted ──► UnderReview ──► Resolved | Rejected
///       │              │
///       └──────────────┴────────► Withdrawn
/// </code>
/// Every transition is appended to <see cref="History"/> and raises <see cref="DisputeStatusChanged"/>.
/// </summary>
public sealed class Dispute : AggregateRoot
{
    public const int MinDescriptionLength = 10;
    public const int MaxDescriptionLength = 1000;
    public const int MaxNoteLength = 500;

    private static readonly Dictionary<DisputeStatus, DisputeStatus[]> AllowedTransitions = new()
    {
        [DisputeStatus.Submitted] = [DisputeStatus.UnderReview, DisputeStatus.Withdrawn],
        [DisputeStatus.UnderReview] = [DisputeStatus.Resolved, DisputeStatus.Rejected, DisputeStatus.Withdrawn],
        [DisputeStatus.Resolved] = [],
        [DisputeStatus.Rejected] = [],
        [DisputeStatus.Withdrawn] = [],
    };

    private readonly List<DisputeStatusChange> _history = [];

    private Dispute()
    {
    }

    /// <summary>Human-friendly reference quoted to the customer, e.g. <c>DSP-261202-7KQ2M</c>.</summary>
    public string Reference { get; private set; } = string.Empty;

    public Guid CustomerId { get; private set; }

    public Guid TransactionId { get; private set; }

    public DisputeReason Reason { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = Money.DefaultCurrency;

    public DisputeStatus Status { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public DateTimeOffset LastUpdatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public string? ResolutionNote { get; private set; }

    public Guid? RefundTransactionId { get; private set; }

    /// <summary>Optimistic-concurrency token; changes on every transition.</summary>
    public Guid Version { get; private set; }

    public IReadOnlyList<DisputeStatusChange> History => _history.AsReadOnly();

    public bool CanWithdraw => Status.IsOpen();

    public static Result<Dispute> Open(
        Transaction transaction,
        Guid customerId,
        DisputeReason reason,
        string description,
        string reference,
        bool hasBlockingDispute,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        var eligibility = DisputeEligibility.Evaluate(transaction, hasBlockingDispute, now);
        if (eligibility.IsFailure)
        {
            return eligibility.Error;
        }

        if (!Enum.IsDefined(reason))
        {
            return DisputeErrors.InvalidReason;
        }

        var statement = description?.Trim() ?? string.Empty;
        if (statement.Length is < MinDescriptionLength or > MaxDescriptionLength)
        {
            return DisputeErrors.DescriptionLength(MinDescriptionLength, MaxDescriptionLength);
        }

        var dispute = new Dispute
        {
            Reference = reference,
            CustomerId = customerId,
            TransactionId = transaction.Id,
            Reason = reason,
            Description = statement,
            Amount = transaction.Amount,
            Currency = transaction.Currency,
            Status = DisputeStatus.Submitted,
            SubmittedAt = now,
            LastUpdatedAt = now,
            Version = Guid.NewGuid(),
        };

        dispute._history.Add(new DisputeStatusChange(
            dispute.Id, fromStatus: null, DisputeStatus.Submitted, DisputeActor.Customer, "Dispute submitted.", now));

        dispute.Raise(new DisputeSubmitted(dispute.Id, customerId, reference, transaction.MerchantName, dispute.Amount, now));

        return dispute;
    }

    public Result StartReview(DateTimeOffset now) =>
        TransitionTo(DisputeStatus.UnderReview, DisputeActor.DisputesTeam, "A disputes analyst is reviewing your claim.", now);

    public Result Resolve(string note, Guid refundTransactionId, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);

        var result = TransitionTo(DisputeStatus.Resolved, DisputeActor.DisputesTeam, note, now);
        if (result.IsSuccess)
        {
            ResolutionNote = note;
            RefundTransactionId = refundTransactionId;
        }

        return result;
    }

    public Result Reject(string note, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);

        var result = TransitionTo(DisputeStatus.Rejected, DisputeActor.DisputesTeam, note, now);
        if (result.IsSuccess)
        {
            ResolutionNote = note;
        }

        return result;
    }

    public Result Withdraw(string? reason, DateTimeOffset now)
    {
        if (!CanWithdraw)
        {
            return DisputeErrors.CannotWithdraw(Status);
        }

        var trimmed = reason?.Trim();
        var note = string.IsNullOrEmpty(trimmed)
            ? "Dispute withdrawn by customer."
            : $"Dispute withdrawn by customer: {Truncate(trimmed, MaxNoteLength)}";

        return TransitionTo(DisputeStatus.Withdrawn, DisputeActor.Customer, note, now);
    }

    private Result TransitionTo(DisputeStatus next, DisputeActor actor, string note, DateTimeOffset now)
    {
        if (!AllowedTransitions[Status].Contains(next))
        {
            return DisputeErrors.InvalidTransition(Status, next);
        }

        var previous = Status;
        Status = next;
        LastUpdatedAt = now;
        Version = Guid.NewGuid();

        if (!next.IsOpen())
        {
            ClosedAt = now;
        }

        _history.Add(new DisputeStatusChange(Id, previous, next, actor, note, now));
        Raise(new DisputeStatusChanged(Id, CustomerId, Reference, previous, next, note, now));

        return Result.Success();
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
