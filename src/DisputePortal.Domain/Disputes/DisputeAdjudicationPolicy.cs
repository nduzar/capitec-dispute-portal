namespace DisputePortal.Domain.Disputes;

public sealed record AdjudicationDecision(bool InCustomerFavour, string Note);

/// <summary>
/// Deterministic stand-in for a disputes analyst. In a real bank this would be a case-management
/// workflow; here it lets the portal demonstrate the full lifecycle (including refunds) end to end.
/// </summary>
public static class DisputeAdjudicationPolicy
{
    public static AdjudicationDecision Decide(DisputeReason reason, decimal amount, bool duplicateChargeFound, decimal fastTrackRefundLimit) =>
        reason switch
        {
            DisputeReason.UnauthorisedTransaction => new(
                true,
                "We confirmed this transaction was not authorised by you. The full amount has been refunded and a replacement card has been ordered."),

            DisputeReason.DuplicateCharge when duplicateChargeFound => new(
                true,
                "We confirmed you were charged twice for the same purchase. The duplicate amount has been refunded."),

            DisputeReason.DuplicateCharge => new(
                false,
                "We could not find a matching duplicate charge on your account. The merchant's records show a single valid transaction."),

            _ when amount <= fastTrackRefundLimit => new(
                true,
                "Your dispute qualifies for fast-track resolution. The amount has been refunded to your account."),

            _ => new(
                false,
                "The merchant provided evidence that the goods or services were supplied as agreed. If you have new information, please contact us."),
        };
}
