using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using DisputePortal.Api.Infrastructure;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;

namespace DisputePortal.Api.Extensions;

internal static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JsonOptions>(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        });

        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
            if (context.HttpContext.Items.TryGetValue(CorrelationIdMiddleware.ItemKey, out var correlationId))
            {
                context.ProblemDetails.Extensions["correlationId"] = correlationId;
            }
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        // Honour X-Forwarded-Proto from the (loopback) reverse proxy so Secure cookies work behind TLS termination.
        services.Configure<ForwardedHeadersOptions>(options =>
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

        services.AddCookieAuthentication(configuration);
        services.AddAuthorization();
        services.AddApiRateLimiting();

        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info = new OpenApiInfo
            {
                Title = "Dispute Portal API",
                Version = "v1",
                Description =
                    "Customer-facing API for viewing transactions and raising and tracking transaction disputes. " +
                    "Authenticate with POST /api/v1/auth/login; the session is held in an HttpOnly cookie.",
            };
            return Task.CompletedTask;
        }));

        var keysDirectory = configuration["DataProtection:KeysDirectory"];
        var dataProtection = services.AddDataProtection().SetApplicationName("DisputePortal");
        if (!string.IsNullOrWhiteSpace(keysDirectory))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysDirectory));
        }

        return services;
    }

    private static void AddCookieAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var sessionMinutes = configuration.GetValue("Auth:SessionMinutes", 20);

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                // HttpOnly + SameSite=Strict: the session is unreadable from JavaScript (XSS cannot steal it)
                // and is never attached to cross-site requests (CSRF). See docs/adr/0004.
                options.Cookie.Name = "dp_session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(sessionMinutes);
                options.SlidingExpiration = true;

                // APIs answer with status codes; they never redirect to an HTML login page.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            });
    }

    private static void AddApiRateLimiting(this IServiceCollection services)
    {
        static int Limit(HttpContext context, string key, int fallback) =>
            context.RequestServices.GetRequiredService<IConfiguration>().GetValue($"RateLimiting:{key}", fallback);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = "You have made too many requests. Please wait a moment and try again.",
                    },
                });
            };

            // Brute-force protection for credentials, partitioned by client IP.
            options.AddPolicy(RateLimitPolicies.Login, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Limit(context, "LoginPermitsPerMinute", 10),
                    Window = TimeSpan.FromMinutes(1),
                }));

            // General fairness limit per signed-in customer (or IP when anonymous).
            options.AddPolicy(RateLimitPolicies.Api, context => RateLimitPartition.GetTokenBucketLimiter(
                context.User.Identity?.IsAuthenticated == true
                    ? $"user:{context.User.GetCustomerIdOrDefault()}"
                    : $"ip:{context.Connection.RemoteIpAddress}",
                _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = Limit(context, "ApiPermitsPerMinute", 300),
                    TokensPerPeriod = Limit(context, "ApiPermitsPerMinute", 300),
                    ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
    }
}
