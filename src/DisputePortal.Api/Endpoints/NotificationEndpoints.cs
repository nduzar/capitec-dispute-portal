using System.Security.Claims;
using DisputePortal.Api.Infrastructure;
using DisputePortal.Application.Notifications;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Endpoints;

internal static class NotificationEndpoints
{
    public static RouteGroupBuilder MapNotificationEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/notifications").WithTags("Notifications");

        group.MapGet(string.Empty, GetFeedAsync)
            .WithName("GetNotifications")
            .WithSummary("Latest notifications and the unread count");

        group.MapPost("/{notificationId:guid}/read", MarkReadAsync)
            .WithName("MarkNotificationRead")
            .WithSummary("Mark one notification as read");

        group.MapPost("/read-all", MarkAllReadAsync)
            .WithName("MarkAllNotificationsRead")
            .WithSummary("Mark every notification as read");

        return api;
    }

    private static async Task<Ok<NotificationFeedDto>> GetFeedAsync(
        ClaimsPrincipal user, GetNotificationsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(user.GetCustomerId(), cancellationToken));

    private static async Task<Results<NoContent, ProblemHttpResult>> MarkReadAsync(
        Guid notificationId, ClaimsPrincipal user, MarkNotificationReadHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), notificationId, cancellationToken);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }

    private static async Task<NoContent> MarkAllReadAsync(
        ClaimsPrincipal user, MarkAllNotificationsReadHandler handler, CancellationToken cancellationToken)
    {
        await handler.HandleAsync(user.GetCustomerId(), cancellationToken);
        return TypedResults.NoContent();
    }
}
