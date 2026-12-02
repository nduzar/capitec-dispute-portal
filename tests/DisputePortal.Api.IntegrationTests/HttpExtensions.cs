using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DisputePortal.Application.Common;
using DisputePortal.Application.Disputes;
using DisputePortal.Application.Transactions;

namespace DisputePortal.Api.IntegrationTests;

internal sealed record Problem(int Status, string? Title, string? Detail, string? Code, string? CorrelationId, Dictionary<string, string[]>? Errors);

internal static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json);
        return body ?? throw new InvalidOperationException($"Empty {typeof(T).Name} body.");
    }

    public static async Task<Problem> ReadProblemAsync(this HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        response.StatusCode.ShouldBe(expectedStatus);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        return await response.ReadAsync<Problem>();
    }

    public static async Task<IReadOnlyList<TransactionDto>> SearchTransactionsAsync(this HttpClient client, string search)
    {
        var page = await client.GetFromJsonAsync<PagedResult<TransactionDto>>(
            $"/api/v1/transactions?pageSize=100&search={Uri.EscapeDataString(search)}", ApiFactory.Json);
        return page!.Items;
    }

    public static async Task<TransactionDto> FirstDisputableAsync(this HttpClient client, string search)
    {
        var transactions = await client.SearchTransactionsAsync(search);
        return transactions.First(t => t.CanDispute);
    }

    public static Task<HttpResponseMessage> CreateDisputeAsync(this HttpClient client, Guid transactionId, string reason = "DuplicateCharge", string description = "I was charged twice for this order.") =>
        client.PostAsJsonAsync("/api/v1/disputes", new { transactionId, reason, description }, ApiFactory.Json);

    public static async Task<DisputeDetailsDto> CreateDisputeOkAsync(this HttpClient client, Guid transactionId, string reason = "DuplicateCharge")
    {
        var response = await client.CreateDisputeAsync(transactionId, reason);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await response.ReadAsync<DisputeDetailsDto>();
    }

    public static JsonElement Json(this string body) => JsonDocument.Parse(body).RootElement;
}
