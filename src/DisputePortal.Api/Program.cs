using DisputePortal.Api.Endpoints;
using DisputePortal.Api.Extensions;
using DisputePortal.Application;
using DisputePortal.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// The logger is owned (and flushed on shutdown) by the DI container rather than the static Log class,
// which keeps parallel test hosts isolated from each other.
builder.Services.AddSerilog(
    (services, logger) => logger
        .ReadFrom.Configuration(builder.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext(),
    preserveStaticLogger: true);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddApi(builder.Configuration);

var app = builder.Build();

await app.InitialiseDatabaseAsync();

app.UseApiPipeline();
app.MapApiEndpoints();
app.MapSpaFallback();

await app.RunAsync();

/// <summary>Entry point marker for <c>WebApplicationFactory</c> in integration tests.</summary>
public partial class Program;
