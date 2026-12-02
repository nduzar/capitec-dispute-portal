using System.Net;
using System.Net.Http.Json;
using DisputePortal.Application.Accounts;
using DisputePortal.Application.Common;
using DisputePortal.Application.Disputes;
using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Application.Notifications;
using DisputePortal.Application.Transactions;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Transactions;
using DisputePortal.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;

namespace DisputePortal.Api.IntegrationTests;

public sealed class TransactionEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Customers_only_ever_see_transactions_on_their_own_accounts()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);
        var accountIds = (await client.GetFromJsonAsync<List<AccountDto>>("/api/v1/accounts", ApiFactory.Json))!.Select(a => a.Id).ToHashSet();

        var page = await client.GetFromJsonAsync<PagedResult<TransactionDto>>("/api/v1/transactions?pageSize=100", ApiFactory.Json);

        accountIds.Count.ShouldBe(2);
        page!.TotalCount.ShouldBeGreaterThan(100);
        page.Items.Count.ShouldBe(100);
        page.Items.ShouldAllBe(t => accountIds.Contains(t.AccountId));
        page.Items.ShouldBeInOrder(SortDirection.Descending, Comparer<TransactionDto>.Create((a, b) => a.TransactionDate.CompareTo(b.TransactionDate)));
    }

    [Fact]
    public async Task Another_customers_transaction_is_indistinguishable_from_a_missing_one()
    {
        var johan = await factory.SignInAsync(DemoCustomers.Johan);
        var johansTransaction = (await johan.SearchTransactionsAsync("Netflix"))[0];
        var thandi = await factory.SignInAsync(DemoCustomers.Thandi);

        var response = await thandi.GetAsync($"/api/v1/transactions/{johansTransaction.Id}");

        (await response.ReadProblemAsync(HttpStatusCode.NotFound)).Code.ShouldBe("transaction.not_found");
    }

    [Fact]
    public async Task Search_and_direction_filters_are_applied()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var takealot = await client.SearchTransactionsAsync("takealot");
        var credits = await client.GetFromJsonAsync<PagedResult<TransactionDto>>("/api/v1/transactions?direction=Credit&pageSize=100", ApiFactory.Json);

        takealot.ShouldNotBeEmpty();
        takealot.ShouldAllBe(t => t.MerchantName.Contains("Takealot", StringComparison.OrdinalIgnoreCase));
        credits!.Items.ShouldAllBe(t => t.Direction == TransactionDirection.Credit && !t.CanDispute);
    }

    [Fact]
    public async Task Transactions_outside_the_dispute_window_explain_why_they_cannot_be_disputed()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var old = (await client.SearchTransactionsAsync("Builders Warehouse")).ShouldHaveSingleItem();

        old.CanDispute.ShouldBeFalse();
        old.DisputeBlockedReason.ShouldBe("Transactions can only be disputed within 120 days of the transaction date.");
    }

    [Theory]
    [InlineData("pageSize=500", "PageSize")]
    [InlineData("page=0", "Page")]
    [InlineData("from=2026-06-01&to=2026-05-01", "To")]
    public async Task Invalid_query_parameters_return_400(string query, string field)
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var response = await client.GetAsync($"/api/v1/transactions?{query}");

        (await response.ReadProblemAsync(HttpStatusCode.BadRequest)).Errors.ShouldNotBeNull().ShouldContainKey(field);
    }
}

public sealed class DisputeEndpointTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Creating_a_dispute_returns_201_with_location_and_sends_a_confirmation()
    {
        var client = await factory.SignInAsync(DemoCustomers.Ayesha);
        var transaction = await client.FirstDisputableAsync("Hi-Fi Corporation");

        var response = await client.CreateDisputeAsync(transaction.Id, "GoodsOrServicesNotReceived", "The TV I ordered was never delivered.");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var dispute = await response.ReadAsync<DisputeDetailsDto>();
        response.Headers.Location!.ToString().ShouldBe($"/api/v1/disputes/{dispute.Id}");
        dispute.Status.ShouldBe(DisputeStatus.Submitted);
        dispute.Reference.ShouldStartWith("DSP-");
        dispute.Amount.ShouldBe(transaction.Amount);
        dispute.ReasonLabel.ShouldBe("I didn't receive what I paid for");

        var feed = await client.GetFromJsonAsync<NotificationFeedDto>("/api/v1/notifications", ApiFactory.Json);
        feed!.Items.ShouldContain(n => n.DisputeId == dispute.Id && n.Title.Contains(dispute.Reference));
        feed.UnreadCount.ShouldBeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task Disputing_the_same_transaction_twice_returns_409()
    {
        var client = await factory.SignInAsync(DemoCustomers.Ayesha);
        var transaction = await client.FirstDisputableAsync("PAYPAL");
        await client.CreateDisputeOkAsync(transaction.Id, "UnauthorisedTransaction");

        var duplicate = await client.CreateDisputeAsync(transaction.Id, "UnauthorisedTransaction");

        (await duplicate.ReadProblemAsync(HttpStatusCode.Conflict)).Code.ShouldBe("dispute.already_exists");
        var reloaded = await client.GetFromJsonAsync<TransactionDto>($"/api/v1/transactions/{transaction.Id}", ApiFactory.Json);
        reloaded!.CanDispute.ShouldBeFalse();
        reloaded.Dispute.ShouldNotBeNull().Status.ShouldBe(DisputeStatus.Submitted);
    }

    [Fact]
    public async Task Disputing_a_credit_returns_422_business_rule_violation()
    {
        var client = await factory.SignInAsync(DemoCustomers.Ayesha);
        var salary = (await client.SearchTransactionsAsync("Salary"))[0];

        var response = await client.CreateDisputeAsync(salary.Id);

        (await response.ReadProblemAsync(HttpStatusCode.UnprocessableEntity)).Code.ShouldBe("dispute.transaction_is_credit");
    }

    [Fact]
    public async Task An_invalid_dispute_request_returns_400_with_field_errors()
    {
        var client = await factory.SignInAsync(DemoCustomers.Ayesha);

        var response = await client.PostAsJsonAsync("/api/v1/disputes", new { transactionId = Guid.Empty, reason = "Other", description = "short" });

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors.ShouldNotBeNull().Keys.ShouldBe(new[] { "TransactionId", "Description" }, ignoreOrder: true);
    }

    [Fact]
    public async Task Customers_cannot_read_or_withdraw_another_customers_dispute()
    {
        var thandi = await factory.SignInAsync(DemoCustomers.Thandi);
        var thandisDispute = (await thandi.GetFromJsonAsync<PagedResult<DisputeListItemDto>>("/api/v1/disputes?status=Closed", ApiFactory.Json))!.Items[0];
        var johan = await factory.SignInAsync(DemoCustomers.Johan);

        (await johan.GetAsync($"/api/v1/disputes/{thandisDispute.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await johan.PostAsJsonAsync($"/api/v1/disputes/{thandisDispute.Id}/withdraw", new { reason = (string?)null })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Withdrawing_closes_the_dispute_and_frees_the_transaction_to_be_disputed_again()
    {
        var client = await factory.SignInAsync(DemoCustomers.Johan);
        var transaction = await client.FirstDisputableAsync("Spotify");
        var dispute = await client.CreateDisputeOkAsync(transaction.Id, "CancelledSubscription");

        var response = await client.PostAsJsonAsync($"/api/v1/disputes/{dispute.Id}/withdraw", new WithdrawDisputeRequest("Spotify refunded me."), ApiFactory.Json);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var withdrawn = await response.ReadAsync<DisputeDetailsDto>();
        withdrawn.Status.ShouldBe(DisputeStatus.Withdrawn);
        withdrawn.CanWithdraw.ShouldBeFalse();
        withdrawn.History.Select(h => h.ToStatus).ShouldBe(new[] { DisputeStatus.Submitted, DisputeStatus.Withdrawn });

        var again = await client.PostAsJsonAsync($"/api/v1/disputes/{dispute.Id}/withdraw", new WithdrawDisputeRequest(null), ApiFactory.Json);
        (await again.ReadProblemAsync(HttpStatusCode.Conflict)).Code.ShouldBe("dispute.cannot_withdraw");

        var reloaded = await client.GetFromJsonAsync<TransactionDto>($"/api/v1/transactions/{transaction.Id}", ApiFactory.Json);
        reloaded!.CanDispute.ShouldBeTrue();
    }

    [Fact]
    public async Task The_history_view_lists_closed_disputes_separately_from_open_ones()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var closed = await client.GetFromJsonAsync<PagedResult<DisputeListItemDto>>("/api/v1/disputes?status=Closed", ApiFactory.Json);
        var summary = await client.GetFromJsonAsync<DisputeSummaryDto>("/api/v1/disputes/summary", ApiFactory.Json);

        closed!.Items.Select(d => d.Status).ShouldBe(new[] { DisputeStatus.Withdrawn, DisputeStatus.Resolved, DisputeStatus.Rejected }, ignoreOrder: true);
        closed.Items.ShouldAllBe(d => d.ClosedAt != null);
        summary!.Resolved.ShouldBeGreaterThanOrEqualTo(1);
        summary.TotalRefunded.ShouldBeGreaterThanOrEqualTo(3_450m);

        var detail = await client.GetFromJsonAsync<DisputeDetailsDto>($"/api/v1/disputes/{closed.Items.Single(d => d.Status == DisputeStatus.Resolved).Id}", ApiFactory.Json);
        detail!.History.Select(h => h.ToStatus).ShouldBe(new[] { DisputeStatus.Submitted, DisputeStatus.UnderReview, DisputeStatus.Resolved });
        detail.RefundTransactionId.ShouldNotBeNull();
    }

    [Fact]
    public async Task Back_office_processing_resolves_a_genuine_duplicate_and_refunds_the_customer()
    {
        var client = await factory.SignInAsync(DemoCustomers.Johan);
        // The seeded scenario: the same R1 249 Takealot order charged twice, two minutes apart.
        var duplicate = (await client.SearchTransactionsAsync("Takealot")).First(t => t.Amount == 1249m && t.CanDispute);
        var dispute = await client.CreateDisputeOkAsync(duplicate.Id, "DuplicateCharge");

        // Two passes of the (normally scheduled) back-office: Submitted -> UnderReview -> decision.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var backOffice = scope.ServiceProvider.GetRequiredService<DisputeAdjudicationService>();
            await backOffice.ProcessDueDisputesAsync(CancellationToken.None);
            await backOffice.ProcessDueDisputesAsync(CancellationToken.None);
        }

        var resolved = await client.GetFromJsonAsync<DisputeDetailsDto>($"/api/v1/disputes/{dispute.Id}", ApiFactory.Json);
        resolved!.Status.ShouldBe(DisputeStatus.Resolved);
        resolved.RefundTransactionId.ShouldNotBeNull();

        var refund = await client.GetFromJsonAsync<TransactionDto>($"/api/v1/transactions/{resolved.RefundTransactionId}", ApiFactory.Json);
        refund!.Direction.ShouldBe(TransactionDirection.Credit);
        refund.Amount.ShouldBe(duplicate.Amount);
        refund.Description.ShouldContain(dispute.Reference);
    }

    [Fact]
    public async Task Reasons_are_served_for_the_dispute_form()
    {
        var client = await factory.SignInAsync(DemoCustomers.Ayesha);

        var reasons = await client.GetFromJsonAsync<List<DisputeReasonDto>>("/api/v1/disputes/reasons", ApiFactory.Json);

        reasons!.Select(r => r.Code).ShouldBe(Enum.GetValues<DisputeReason>());
    }
}
