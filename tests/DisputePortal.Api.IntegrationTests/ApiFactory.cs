using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DisputePortal.Application.Auth;
using DisputePortal.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace DisputePortal.Api.IntegrationTests;

/// <summary>
/// Boots the real application (middleware, auth, migrations, demo seed) against a throw-away SQLite file.
/// Background workers are disabled so tests control exactly when back-office processing happens.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"dispute-portal-tests-{Guid.NewGuid():N}.db");

    protected virtual int LoginPermitsPerMinute => 1_000;

    public ValueTask InitializeAsync()
    {
        _ = Server; // start the host (runs migrations and seeding)
        return ValueTask.CompletedTask;
    }

    public async Task<HttpClient> SignInAsync(DemoCustomer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(customer.Email, DemoCustomers.Password));
        response.EnsureSuccessStatusCode();
        return client;
    }

    public HttpClient CreateAnonymousClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        GC.SuppressFinalize(this);

        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            try
            {
                File.Delete(_databasePath + suffix);
            }
            catch (IOException)
            {
                // Best effort: the OS temp directory is cleaned up eventually.
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_databasePath}");
        builder.UseSetting("DisputeProcessing:Enabled", "false");
        builder.UseSetting("DisputeProcessing:ReviewAfter", "00:00:00");
        builder.UseSetting("DisputeProcessing:DecisionAfter", "00:00:00");
        builder.UseSetting("Notifications:DispatchEnabled", "false");
        builder.UseSetting("RateLimiting:LoginPermitsPerMinute", LoginPermitsPerMinute.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RateLimiting:ApiPermitsPerMinute", "100000");
    }
}

/// <summary>Same app with a deliberately tiny login allowance, to prove brute-force protection works.</summary>
public sealed class StrictRateLimitApiFactory : ApiFactory
{
    public const int Limit = 3;

    protected override int LoginPermitsPerMinute => Limit;
}
