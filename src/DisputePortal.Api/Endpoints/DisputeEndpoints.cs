using System.Security.Claims;
using DisputePortal.Api.Infrastructure;
using DisputePortal.Application.Common;
using DisputePortal.Application.Disputes;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DisputePortal.Api.Endpoints;

internal static class DisputeEndpoints
{
    public static RouteGroupBuilder MapDisputeEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/disputes").WithTags("Disputes");

        group.MapGet(string.Empty, GetDisputesAsync)
            .Validate<DisputeQuery>()
            .WithName("GetDisputes")
            .WithSummary("List disputes (open, closed history, or all)");

        group.MapGet("/summary", GetSummaryAsync)
            .WithName("GetDisputeSummary")
            .WithSummary("Counts by status and total refunded");

        group.MapGet("/reasons", () => TypedResults.Ok(DisputeReasonCatalogue.All))
            .WithName("GetDisputeReasons")
            .WithSummary("Reasons a customer can choose when raising a dispute");

        group.MapGet("/{disputeId:guid}", GetDisputeAsync)
            .WithName("GetDispute")
            .WithSummary("Get a dispute with its full status history");

        group.MapPost(string.Empty, CreateDisputeAsync)
            .Validate<CreateDisputeRequest>()
            .WithName("CreateDispute")
            .WithSummary("Dispute a transaction")
            .WithDescription(
                "Opens a dispute for one of the customer's settled debit transactions within the dispute window. " +
                "A transaction can have only one active dispute. A confirmation notification is issued.");

        group.MapPost("/{disputeId:guid}/withdraw", WithdrawDisputeAsync)
            .Validate<WithdrawDisputeRequest>()
            .WithName("WithdrawDispute")
            .WithSummary("Withdraw an open dispute");

        return api;
    }

    private static async Task<Ok<PagedResult<DisputeListItemDto>>> GetDisputesAsync(
        [AsParameters] DisputeQuery query, ClaimsPrincipal user, GetDisputesHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(user.GetCustomerId(), query, cancellationToken));

    private static async Task<Ok<DisputeSummaryDto>> GetSummaryAsync(
        ClaimsPrincipal user, GetDisputeSummaryHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(user.GetCustomerId(), cancellationToken));

    private static async Task<Results<Ok<DisputeDetailsDto>, ProblemHttpResult>> GetDisputeAsync(
        Guid disputeId, ClaimsPrincipal user, GetDisputeByIdHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), disputeId, cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    private static async Task<Results<Created<DisputeDetailsDto>, ProblemHttpResult>> CreateDisputeAsync(
        CreateDisputeRequest request, ClaimsPrincipal user, CreateDisputeHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), request, cancellationToken);
        return result.IsSuccess
            ? TypedResults.Created($"{ApiEndpoints.Prefix}/disputes/{result.Value.Id}", result.Value)
            : result.Error.ToProblem();
    }

    private static async Task<Results<Ok<DisputeDetailsDto>, ProblemHttpResult>> WithdrawDisputeAsync(
        Guid disputeId, WithdrawDisputeRequest request, ClaimsPrincipal user, WithdrawDisputeHandler handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(user.GetCustomerId(), disputeId, request, cancellationToken);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }
}
