using System.Net;
using System.Net.Http.Json;
using DisputePortal.Application.Auth;
using DisputePortal.Infrastructure.Persistence.Seeding;

namespace DisputePortal.Api.IntegrationTests;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Signing_in_issues_an_httponly_samesite_strict_session_cookie()
    {
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(DemoCustomers.Thandi.Email, DemoCustomers.Password));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cookie = response.Headers.GetValues("Set-Cookie").ShouldHaveSingleItem().ToLowerInvariant();
        cookie.ShouldStartWith("dp_session=");
        cookie.ShouldContain("httponly");
        cookie.ShouldContain("samesite=strict");
        (await response.ReadAsync<CustomerProfileDto>()).Email.ShouldBe(DemoCustomers.Thandi.Email);
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_without_revealing_which_part_was_wrong()
    {
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(DemoCustomers.Thandi.Email, "not-the-password"));

        var problem = await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
        problem.Code.ShouldBe("auth.invalid_credentials");
        problem.Detail.ShouldBe("The e-mail address or password is incorrect.");
        response.Headers.Contains("Set-Cookie").ShouldBeFalse();
    }

    [Fact]
    public async Task Malformed_login_returns_400_with_field_errors()
    {
        var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("not-an-email", ""));

        var problem = await response.ReadProblemAsync(HttpStatusCode.BadRequest);
        problem.Errors.ShouldNotBeNull().Keys.ShouldBe(new[] { "Email", "Password" }, ignoreOrder: true);
    }

    [Theory]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/accounts")]
    [InlineData("/api/v1/transactions")]
    [InlineData("/api/v1/disputes")]
    [InlineData("/api/v1/notifications")]
    public async Task Protected_endpoints_require_a_session(string path)
    {
        var response = await factory.CreateAnonymousClient().GetAsync(path);

        await response.ReadProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_the_profile_and_logout_ends_the_session()
    {
        var client = await factory.SignInAsync(DemoCustomers.Johan);

        var me = await client.GetFromJsonAsync<CustomerProfileDto>("/api/v1/auth/me", ApiFactory.Json);
        me!.FirstName.ShouldBe("Johan");

        (await client.PostAsync("/api/v1/auth/logout", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/v1/auth/me")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}

public sealed class PlatformTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_report_healthy(string path)
    {
        var response = await factory.CreateAnonymousClient().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Api_responses_carry_security_headers_and_are_never_cached()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var response = await client.GetAsync("/api/v1/accounts");

        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(new[] { "nosniff" });
        response.Headers.GetValues("X-Frame-Options").ShouldBe(new[] { "DENY" });
        response.Headers.GetValues("Content-Security-Policy").Single().ShouldContain("frame-ancestors 'none'");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    public async Task A_supplied_correlation_id_is_echoed_and_included_in_errors()
    {
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "test-correlation-123");

        var response = await client.GetAsync("/api/v1/disputes");

        response.Headers.GetValues("X-Correlation-ID").ShouldBe(new[] { "test-correlation-123" });
        (await response.ReadProblemAsync(HttpStatusCode.Unauthorized)).CorrelationId.ShouldBe("test-correlation-123");
    }

    [Fact]
    public async Task Unknown_api_routes_return_a_404_problem_rather_than_the_spa()
    {
        var client = await factory.SignInAsync(DemoCustomers.Thandi);

        var response = await client.GetAsync("/api/v1/does-not-exist");

        await response.ReadProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_openapi_document_describes_the_dispute_endpoints()
    {
        var document = await factory.CreateAnonymousClient().GetStringAsync("/openapi/v1.json");

        var paths = document.Json().GetProperty("paths");
        paths.TryGetProperty("/api/v1/disputes", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/disputes/{disputeId}/withdraw", out _).ShouldBeTrue();
    }
}

public sealed class RateLimitingTests(StrictRateLimitApiFactory factory) : IClassFixture<StrictRateLimitApiFactory>
{
    [Fact]
    public async Task Repeated_login_attempts_are_throttled_with_retry_after()
    {
        var client = factory.CreateAnonymousClient();
        var attempt = new LoginRequest(DemoCustomers.Ayesha.Email, "guessing");

        for (var i = 0; i < StrictRateLimitApiFactory.Limit; i++)
        {
            (await client.PostAsJsonAsync("/api/v1/auth/login", attempt)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var throttled = await client.PostAsJsonAsync("/api/v1/auth/login", attempt);

        await throttled.ReadProblemAsync(HttpStatusCode.TooManyRequests);
        throttled.Headers.RetryAfter.ShouldNotBeNull();
    }
}
