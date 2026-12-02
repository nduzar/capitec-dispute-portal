namespace DisputePortal.Application.Disputes.Processing;

/// <summary>Timings for the simulated disputes back-office (see <see cref="DisputeAdjudicationService"/>).</summary>
public sealed class DisputeProcessingOptions
{
    public const string SectionName = "DisputeProcessing";

    public bool Enabled { get; set; } = true;

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How long a dispute waits in <c>Submitted</c> before an analyst picks it up.</summary>
    public TimeSpan ReviewAfter { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>How long a dispute stays <c>UnderReview</c> before a decision is made.</summary>
    public TimeSpan DecisionAfter { get; set; } = TimeSpan.FromSeconds(40);

    /// <summary>Disputes at or below this amount are refunded without merchant investigation.</summary>
    public decimal FastTrackRefundLimit { get; set; } = 1500m;

    public int BatchSize { get; set; } = 50;

    public bool IsValid() =>
        PollInterval > TimeSpan.Zero &&
        ReviewAfter >= TimeSpan.Zero &&
        DecisionAfter >= TimeSpan.Zero &&
        FastTrackRefundLimit >= 0 &&
        BatchSize is > 0 and <= 500;
}
