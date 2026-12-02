using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Disputes;

/// <summary>Append-only audit record of a dispute's lifecycle. Never updated or deleted.</summary>
public sealed class DisputeStatusChange : Entity
{
    private DisputeStatusChange()
    {
    }

    internal DisputeStatusChange(
        Guid disputeId,
        DisputeStatus? fromStatus,
        DisputeStatus toStatus,
        DisputeActor actor,
        string note,
        DateTimeOffset occurredAt)
    {
        DisputeId = disputeId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        Actor = actor;
        Note = note;
        OccurredAt = occurredAt;
    }

    public Guid DisputeId { get; private set; }

    public DisputeStatus? FromStatus { get; private set; }

    public DisputeStatus ToStatus { get; private set; }

    public DisputeActor Actor { get; private set; }

    public string Note { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; private set; }
}
