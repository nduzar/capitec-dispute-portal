using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DisputePortal.Infrastructure.BackgroundJobs;

internal sealed class DisputeProcessingWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<DisputeProcessingOptions> options,
    ILogger<DisputeProcessingWorker> logger)
    : PeriodicWorker(scopeFactory, timeProvider, logger)
{
    protected override string Name => "Dispute processing";

    protected override bool Enabled => options.Value.Enabled;

    protected override TimeSpan Interval => options.Value.PollInterval;

    protected override Task<int> RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<DisputeAdjudicationService>().ProcessDueDisputesAsync(cancellationToken);
}

internal sealed class NotificationDispatchWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<NotificationDispatchOptions> options,
    ILogger<NotificationDispatchWorker> logger)
    : PeriodicWorker(scopeFactory, timeProvider, logger)
{
    protected override string Name => "Notification dispatch";

    protected override bool Enabled => options.Value.DispatchEnabled;

    protected override TimeSpan Interval => options.Value.PollInterval;

    protected override Task<int> RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<NotificationDispatchService>().DispatchPendingAsync(cancellationToken);
}
