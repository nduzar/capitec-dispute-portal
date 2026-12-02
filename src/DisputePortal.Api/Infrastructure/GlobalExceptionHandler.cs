using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace DisputePortal.Api.Infrastructure;

/// <summary>
/// Last line of defence: converts unhandled exceptions into RFC 9457 problem details without leaking
/// internals. The correlation id in the payload lets support staff find the full error in the logs.
/// </summary>
internal sealed partial class GlobalExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            BadHttpRequestException badRequest => (
                badRequest.StatusCode,
                "The request is invalid.",
                "The request could not be read. Check the body and parameters and try again."),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "The resource was modified.",
                "This item was changed by another process. Please refresh and try again."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => (
                499,
                "Client closed request.",
                "The request was cancelled."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred.",
                "Something went wrong on our side. Please try again; if the problem persists, quote the correlation id to support."),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            LogHandled(logger, exception.GetType().Name, status, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = detail },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string method, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{ExceptionType} mapped to {StatusCode} for {Method} {Path}")]
    private static partial void LogHandled(ILogger logger, string exceptionType, int statusCode, string method, string path);
}
