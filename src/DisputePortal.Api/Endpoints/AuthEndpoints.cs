using System.Security.Claims;
using DisputePortal.Api.Infrastructure;
using DisputePortal.Application.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Endpoints;

internal static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/auth").WithTags("Authentication");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Login)
            .Validate<LoginRequest>()
            .WithName("Login")
            .WithSummary("Sign in and start a session")
            .WithDescription("Verifies the customer's credentials and issues an HttpOnly, SameSite=Strict session cookie.");

        group.MapPost("/logout", (Delegate)LogoutAsync)
            .AllowAnonymous()
            .WithName("Logout")
            .WithSummary("End the current session");

        group.MapGet("/me", GetCurrentCustomerAsync)
            .WithName("GetCurrentCustomer")
            .WithSummary("Get the signed-in customer's profile");

        return api;
    }

    private static async Task<Results<Ok<CustomerProfileDto>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, LoginHandler handler, HttpContext httpContext, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.ToProblem();
        }

        var profile = result.Value;
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, profile.Id.ToString()),
                new Claim(ClaimTypes.Name, $"{profile.FirstName} {profile.LastName}"),
                new Claim(ClaimTypes.Email, profile.Email),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        // Issuing a fresh cookie on every sign-in also prevents session fixation.
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = false });

        return TypedResults.Ok(profile);
    }

    private static async Task<NoContent> LogoutAsync(HttpContext httpContext)
    {
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CustomerProfileDto>, ProblemHttpResult>> GetCurrentCustomerAsync(
        ClaimsPrincipal user, GetCurrentCustomerHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }
}
