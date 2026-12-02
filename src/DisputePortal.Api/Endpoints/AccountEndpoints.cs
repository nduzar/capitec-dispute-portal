using System.Security.Claims;
using DisputePortal.Api.Infrastructure;
using DisputePortal.Application.Accounts;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Endpoints;

internal static class AccountEndpoints
{
    public static RouteGroupBuilder MapAccountEndpoints(this RouteGroupBuilder api)
    {
        api.MapGroup("/accounts")
            .WithTags("Accounts")
            .MapGet(string.Empty, GetAccountsAsync)
            .WithName("GetAccounts")
            .WithSummary("List the signed-in customer's accounts and balances");

        return api;
    }

    private static async Task<Ok<IReadOnlyList<AccountDto>>> GetAccountsAsync(
        ClaimsPrincipal user, GetAccountsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(user.GetCustomerId(), cancellationToken));
}
