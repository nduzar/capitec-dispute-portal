using System.Security.Claims;
using DisputePortal.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Infrastructure;

internal static class RateLimitPolicies
{
    public const string Login = "login";
    public const string Api = "api";
}

internal static class ClaimsPrincipalExtensions
{
    public static Guid GetCustomerId(this ClaimsPrincipal principal) =>
        principal.GetCustomerIdOrDefault() ?? throw new InvalidOperationException("Authenticated principal has no customer id claim.");

    public static Guid? GetCustomerIdOrDefault(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

internal static class ErrorResults
{
    /// <summary>Maps a domain/application <see cref="Error"/> to an RFC 9457 problem response.</summary>
    public static ProblemHttpResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status500InternalServerError,
        };

        return TypedResults.Problem(
            statusCode: status,
            detail: error.Message,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
    }
}

/// <summary>Validates the first argument of type <typeparamref name="T"/> with FluentValidation before the handler runs.</summary>
internal sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, detail: "A request body is required.");
        }

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (!result.IsValid)
        {
            return TypedResults.ValidationProblem(result.ToDictionary());
        }

        return await next(context);
    }
}

internal static class ValidationFilterExtensions
{
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>().ProducesValidationProblem();
}
