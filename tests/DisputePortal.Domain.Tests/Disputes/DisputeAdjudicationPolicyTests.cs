using DisputePortal.Domain.Disputes;

namespace DisputePortal.Domain.Tests.Disputes;

public sealed class DisputeAdjudicationPolicyTests
{
    private const decimal FastTrackLimit = 1500m;

    [Theory]
    [InlineData(DisputeReason.UnauthorisedTransaction, 25_000, false, true)]
    [InlineData(DisputeReason.DuplicateCharge, 5_000, true, true)]
    [InlineData(DisputeReason.DuplicateCharge, 50, false, false)]
    [InlineData(DisputeReason.IncorrectAmount, 1500, false, true)]
    [InlineData(DisputeReason.IncorrectAmount, 1500.01, false, false)]
    [InlineData(DisputeReason.GoodsOrServicesNotReceived, 4_599, false, false)]
    [InlineData(DisputeReason.CancelledSubscription, 199, false, true)]
    [InlineData(DisputeReason.Other, 99.99, false, true)]
    public void Decides_according_to_reason_amount_and_evidence(DisputeReason reason, double amount, bool duplicateFound, bool expectedInFavour)
    {
        var decision = DisputeAdjudicationPolicy.Decide(reason, (decimal)amount, duplicateFound, FastTrackLimit);

        decision.InCustomerFavour.ShouldBe(expectedInFavour);
        decision.Note.ShouldNotBeNullOrWhiteSpace();
    }
}
