using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DisputePortal.Infrastructure.BackgroundJobs;

/// <summary>
/// Runs a unit of work on a fixed interval in a fresh DI scope. A failing run is logged and retried on
/// the next tick; it never takes the host down. In a multi-instance deployment these jobs would move to
/// a dedicated worker or acquire a distributed lease (see README "Production considerations").
/// </summary>
public abstract partial class PeriodicWorker(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger logger)
    : BackgroundService
{
    protected abstract string Name { get; }

    protected abstract bool Enabled { get; }

    protected abstract TimeSpan Interval { get; }

    protected abstract Task<int> RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            LogDisabled(logger, Name);
            return;
        }

        LogStarted(logger, Name, Interval);
        using var timer = new PeriodicTimer(Interval, timeProvider);

        try
        {
            do
            {
                await RunSafelyAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task RunSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processed = await RunOnceAsync(scope.ServiceProvider, stoppingToken);
            if (processed > 0)
            {
                LogProcessed(logger, Name, processed);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRunFailed(logger, ex, Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Worker} is disabled by configuration")]
    private static partial void LogDisabled(ILogger logger, string worker);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Worker} started (interval {Interval})")]
    private static partial void LogStarted(ILogger logger, string worker, TimeSpan interval);

    [LoggerMessage(Level = LogLevel.Debug, Message = "{Worker} processed {Count} item(s)")]
    private static partial void LogProcessed(ILogger logger, string worker, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Worker} run failed; it will retry on the next interval")]
    private static partial void LogRunFailed(ILogger logger, Exception exception, string worker);
}
