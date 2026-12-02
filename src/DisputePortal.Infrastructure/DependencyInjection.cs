using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Application.Notifications;
using DisputePortal.Infrastructure.BackgroundJobs;
using DisputePortal.Infrastructure.Events;
using DisputePortal.Infrastructure.Notifications;
using DisputePortal.Infrastructure.Persistence;
using DisputePortal.Infrastructure.Persistence.Seeding;
using DisputePortal.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DisputePortal.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Resolved lazily so hosts (and test hosts) can override configuration after registration.
        services.AddDbContext<AppDbContext>((serviceProvider, options) => options.UseSqlite(
            serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' is not configured.")));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<INotificationChannel, SimulatedEmailChannel>();

        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<DatabaseInitialiser>();

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName));

        services.AddOptions<DisputeProcessingOptions>()
            .Bind(configuration.GetSection(DisputeProcessingOptions.SectionName))
            .Validate(o => o.IsValid(), "DisputeProcessing settings are invalid.")
            .ValidateOnStart();

        services.AddOptions<NotificationDispatchOptions>()
            .Bind(configuration.GetSection(NotificationDispatchOptions.SectionName))
            .Validate(o => o.IsValid(), "Notifications settings are invalid.")
            .ValidateOnStart();

        services.AddHostedService<DisputeProcessingWorker>();
        services.AddHostedService<NotificationDispatchWorker>();

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

        return services;
    }
}
