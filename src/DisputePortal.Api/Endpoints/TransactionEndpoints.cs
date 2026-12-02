using System.Security.Claims;
using DisputePortal.Api.Infrastructure;
using DisputePortal.Application.Common;
using DisputePortal.Application.Transactions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Endpoints;

internal static class TransactionEndpoints
{
    public static RouteGroupBuilder MapTransactionEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/transactions").WithTags("Transactions");

        group.MapGet(string.Empty, GetTransactionsAsync)
            .Validate<TransactionQuery>()
            .WithName("GetTransactions")
            .WithSummary("Search the signed-in customer's transactions")
            .WithDescription("Newest first. Each transaction states whether it can be disputed and, if not, why.");

        group.MapGet("/{transactionId:guid}", GetTransactionAsync)
            .WithName("GetTransaction")
            .WithSummary("Get a single transaction");

        return api;
    }

    private static async Task<Ok<PagedResult<TransactionDto>>> GetTransactionsAsync(
        [AsParameters] TransactionQuery query, ClaimsPrincipal user, GetTransactionsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(user.GetCustomerId(), query, cancellationToken));

    private static async Task<Results<Ok<TransactionDto>, ProblemHttpResult>> GetTransactionAsync(
        Guid transactionId, ClaimsPrincipal user, GetTransactionByIdHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), transactionId, cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }
}
