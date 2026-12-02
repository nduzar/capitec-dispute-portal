namespace DisputePortal.Domain.Disputes;

public enum DisputeStatus
{
    Submitted = 1,
    UnderReview = 2,
    Resolved = 3,
    Rejected = 4,
    Withdrawn = 5,
}

public enum DisputeReason
{
    UnauthorisedTransaction = 1,
    DuplicateCharge = 2,
    IncorrectAmount = 3,
    GoodsOrServicesNotReceived = 4,
    CancelledSubscription = 5,
    Other = 6,
}

/// <summary>Who caused a status change; surfaced in the customer-facing audit trail.</summary>
public enum DisputeActor
{
    Customer = 1,
    DisputesTeam = 2,
    System = 3,
}

public static class DisputeStatusExtensions
{
    public static bool IsOpen(this DisputeStatus status) =>
        status is DisputeStatus.Submitted or DisputeStatus.UnderReview;
}
