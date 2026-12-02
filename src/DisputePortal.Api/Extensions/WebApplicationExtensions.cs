using DisputePortal.Api.Infrastructure;
using DisputePortal.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Net.Http.Headers;
using Scalar.AspNetCore;
using Serilog;

namespace DisputePortal.Api.Extensions;

internal static class WebApplicationExtensions
{
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitialiser>().InitialiseAsync();
    }

    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseSerilogRequestLogging(options =>
            options.GetLevel = (context, _, exception) =>
                exception is not null || context.Response.StatusCode >= 500
                    ? Serilog.Events.LogEventLevel.Error
                    : context.Request.Path.StartsWithSegments("/health")
                        ? Serilog.Events.LogEventLevel.Verbose
                        : Serilog.Events.LogEventLevel.Information);

        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = context =>
            {
                // Vite emits content-hashed file names under /assets, so they can be cached forever;
                // index.html must always be revalidated so new deployments are picked up immediately.
                var isHashedAsset = context.Context.Request.Path.StartsWithSegments("/assets");
                context.Context.Response.Headers[HeaderNames.CacheControl] = isHashedAsset
                    ? "public, max-age=31536000, immutable"
                    : "no-cache";
            },
        });

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        if (app.Configuration.GetValue("ApiDocs:Enabled", true))
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

        return app;
    }

    public static WebApplication MapSpaFallback(this WebApplication app)
    {
        // Unknown API routes are real 404s, never the SPA shell.
        app.MapFallback("/api/{**path}", () => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, detail: "No API endpoint matches this path."))
            .ExcludeFromDescription();

        // Client-side routes (e.g. /disputes/123) are served the SPA shell.
        app.MapFallbackToFile("index.html", new StaticFileOptions
        {
            OnPrepareResponse = context => context.Context.Response.Headers[HeaderNames.CacheControl] = "no-cache",
        });

        return app;
    }
}
