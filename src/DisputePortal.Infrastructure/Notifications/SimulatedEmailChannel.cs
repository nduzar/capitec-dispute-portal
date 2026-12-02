using DisputePortal.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace DisputePortal.Infrastructure.Notifications;

/// <summary>
/// Stand-in for an e-mail/SMS provider. It writes a structured log entry instead of sending,
/// with the recipient masked so personal information never lands in log storage.
/// </summary>
public sealed partial class SimulatedEmailChannel(ILogger<SimulatedEmailChannel> logger) : INotificationChannel
{
    public Task SendAsync(OutboundMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();

        LogSimulatedEmail(logger, MaskEmail(message.RecipientEmail), message.Subject, message.NotificationId);
        return Task.CompletedTask;
    }

    public static string MaskEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);

        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 1 ? "***" : $"{email[0]}***{email[at..]}";
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[SIMULATED E-MAIL] To {Recipient}: \"{Subject}\" (notification {NotificationId})")]
    private static partial void LogSimulatedEmail(ILogger logger, string recipient, string subject, Guid notificationId);
}
