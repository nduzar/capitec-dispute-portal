using DisputePortal.Application.Abstractions;
using DisputePortal.Application.Accounts;
using DisputePortal.Application.Auth;
using DisputePortal.Application.Disputes;
using DisputePortal.Application.Disputes.Processing;
using DisputePortal.Application.Notifications;
using DisputePortal.Application.Transactions;
using DisputePortal.Domain.Disputes;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace DisputePortal.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);

        // Use cases are plain classes with explicit dependencies: no mediator indirection to step through.
        services.AddScoped<LoginHandler>();
        services.AddScoped<GetCurrentCustomerHandler>();
        services.AddScoped<GetAccountsHandler>();

        services.AddScoped<TransactionReader>();
        services.AddScoped<GetTransactionsHandler>();
        services.AddScoped<GetTransactionByIdHandler>();

        services.AddScoped<DisputeDetailsReader>();
        services.AddScoped<CreateDisputeHandler>();
        services.AddScoped<WithdrawDisputeHandler>();
        services.AddScoped<GetDisputesHandler>();
        services.AddScoped<GetDisputeByIdHandler>();
        services.AddScoped<GetDisputeSummaryHandler>();
        services.AddScoped<DisputeAdjudicationService>();

        services.AddScoped<GetNotificationsHandler>();
        services.AddScoped<MarkNotificationReadHandler>();
        services.AddScoped<MarkAllNotificationsReadHandler>();
        services.AddScoped<NotificationDispatchService>();

        services.AddScoped<IDomainEventHandler<DisputeSubmitted>, DisputeNotificationHandler>();
        services.AddScoped<IDomainEventHandler<DisputeStatusChanged>, DisputeNotificationHandler>();

        return services;
    }
}
