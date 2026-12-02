using System.Diagnostics;
using Serilog.Context;

namespace DisputePortal.Api.Infrastructure;

/// <summary>
/// Accepts a caller-supplied <c>X-Correlation-ID</c> (if well-formed) or falls back to the W3C trace id,
/// echoes it on the response and attaches it to every log entry and error payload for the request.
/// </summary>
internal sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context);
        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(ItemKey, correlationId))
        {
            await next(context);
        }
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        var supplied = context.Request.Headers[HeaderName].ToString();
        if (supplied.Length is > 0 and <= MaxLength && supplied.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            return supplied;
        }

        return Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;
    }
}
