using DisputePortal.Api.Infrastructure;

namespace DisputePortal.Api.Endpoints;

internal static class ApiEndpoints
{
    public const string Prefix = "/api/v1";

    /// <summary>
    /// Every endpoint under <c>/api/v1</c> requires an authenticated session by default (secure by default);
    /// anonymous endpoints must opt out explicitly with <c>AllowAnonymous()</c>.
    /// </summary>
    public static WebApplication MapApiEndpoints(this WebApplication app)
    {
        var api = app.MapGroup(Prefix)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Api);

        api.MapAuthEndpoints();
        api.MapAccountEndpoints();
        api.MapTransactionEndpoints();
        api.MapDisputeEndpoints();
        api.MapNotificationEndpoints();

        return app;
    }
}
