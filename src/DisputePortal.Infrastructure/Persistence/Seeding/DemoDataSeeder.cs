using DisputePortal.Application.Abstractions;
using DisputePortal.Domain.Accounts;
using DisputePortal.Domain.Customers;
using DisputePortal.Domain.Disputes;
using DisputePortal.Domain.Notifications;
using DisputePortal.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DisputePortal.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds demo customers, accounts, a six-month ledger and a set of historic disputes. Historic disputes
/// are driven through the real domain model (Open → StartReview → Resolve/Reject/Withdraw) so seeded
/// data obeys exactly the same invariants as live data.
/// </summary>
public sealed partial class DemoDataSeeder(
    AppDbContext db,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    ILogger<DemoDataSeeder> logger)
{
    private enum Outcome
    {
        Resolved,
        Rejected,
        Withdrawn,
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Customers.AnyAsync(cancellationToken))
        {
            LogAlreadySeeded(logger);
            return;
        }

        var now = timeProvider.GetUtcNow();

        foreach (var profile in DemoCustomers.All)
        {
            SeedCustomer(profile, now);
        }

        // Domain events from the historic disputes create their notifications here...
        await db.SaveChangesAsync(cancellationToken);

        // ...which happened in the past, so they have long since been delivered and read.
        foreach (var notification in db.ChangeTracker.Entries<Notification>().Select(e => e.Entity))
        {
            notification.MarkDelivered(notification.CreatedAt);
            notification.MarkRead(notification.CreatedAt);
        }

        await db.SaveChangesAsync(cancellationToken);
        db.ChangeTracker.Clear();

        LogSeeded(logger, DemoCustomers.All.Count);
    }

    private void SeedCustomer(DemoCustomer profile, DateTimeOffset now)
    {
        var customer = Customer.Register(
            profile.FirstName, profile.LastName, profile.Email, passwordHasher.Hash(DemoCustomers.Password), now.AddDays(-400));

        var everyday = Account.Open(customer.Id, profile.EverydayAccountNumber, "Everyday Account", AccountType.Transactional, 6_000m);
        var savings = Account.Open(customer.Id, profile.SavingsAccountNumber, "Savings Pocket", AccountType.Savings, 15_000m);

        var ledger = new DemoLedgerBuilder(profile, everyday.Id, savings.Id, now)
            .AddRecurringActivity()
            .AddEverydaySpending()
            .AddDisputeScenarios()
            .AddPendingTransactions();

        db.Customers.Add(customer);
        db.Accounts.AddRange(everyday, savings);

        if (profile == DemoCustomers.Thandi)
        {
            AddHistoricDispute(customer, everyday,
                ledger.AddHistoric(70, "PAYPAL *DIGIMARKET", "PAYPAL *DIGIMARKET online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 3_450m),
                DisputeReason.UnauthorisedTransaction,
                "I have never used this merchant and did not authorise this payment. My card was in my possession.",
                submittedDaysAgo: 68, Outcome.Resolved, now);

            AddHistoricDispute(customer, everyday,
                ledger.AddHistoric(98, "Mr Price Home", "Mr Price Home online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 1_899.99m),
                DisputeReason.GoodsOrServicesNotReceived,
                "I ordered a duvet set that was never delivered. The tracking number has not updated in three weeks.",
                submittedDaysAgo: 95, Outcome.Rejected, now);

            AddHistoricDispute(customer, everyday,
                ledger.AddHistoric(41, "Uber", "Uber trip", TransactionCategory.Transport, TransactionChannel.Online, 187.40m),
                DisputeReason.IncorrectAmount,
                "The fare shown in the app was R96 but I was charged almost double.",
                submittedDaysAgo: 40, Outcome.Withdrawn, now);
        }
        else if (profile == DemoCustomers.Johan)
        {
            AddHistoricDispute(customer, everyday,
                ledger.AddHistoric(52, "Showmax", "Showmax subscription", TransactionCategory.Subscriptions, TransactionChannel.Online, 99m),
                DisputeReason.CancelledSubscription,
                "I cancelled my Showmax subscription last month and have the cancellation e-mail.",
                submittedDaysAgo: 50, Outcome.Resolved, now);
        }

        db.Transactions.AddRange(ledger.Transactions);
        PostToAccounts(ledger.Transactions, everyday, savings);
    }

    private void AddHistoricDispute(
        Customer customer, Account account, Transaction transaction, DisputeReason reason, string description,
        int submittedDaysAgo, Outcome outcome, DateTimeOffset now)
    {
        var submittedAt = now.AddDays(-submittedDaysAgo);
        var dispute = Dispute.Open(
            transaction, customer.Id, reason, description, DisputeReference.Generate(submittedAt), hasBlockingDispute: false, submittedAt).Value;

        switch (outcome)
        {
            case Outcome.Resolved:
            {
                dispute.StartReview(submittedAt.AddHours(20));
                var decidedAt = submittedAt.AddDays(5);
                var decision = DisputeAdjudicationPolicy.Decide(reason, dispute.Amount, duplicateChargeFound: true, fastTrackRefundLimit: decimal.MaxValue);
                var refund = Transaction.DisputeRefund(account.Id, dispute, transaction.MerchantName, decidedAt);
                dispute.Resolve(decision.Note, refund.Id, decidedAt);
                db.Transactions.Add(refund);
                account.Credit(refund.Amount);
                break;
            }

            case Outcome.Rejected:
            {
                dispute.StartReview(submittedAt.AddHours(26));
                var decision = DisputeAdjudicationPolicy.Decide(reason, dispute.Amount, duplicateChargeFound: false, fastTrackRefundLimit: 0m);
                dispute.Reject(decision.Note, submittedAt.AddDays(8));
                break;
            }

            case Outcome.Withdrawn:
                dispute.Withdraw("The merchant corrected the charge.", submittedAt.AddHours(30));
                break;
        }

        db.Disputes.Add(dispute);
    }

    private static void PostToAccounts(IEnumerable<Transaction> transactions, Account everyday, Account savings)
    {
        foreach (var transaction in transactions.OrderBy(t => t.TransactionDate))
        {
            var account = transaction.AccountId == everyday.Id ? everyday : savings;
            if (transaction.Direction == TransactionDirection.Credit)
            {
                account.Credit(transaction.Amount);
            }
            else
            {
                account.Debit(transaction.Amount);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Demo data already present; skipping seed")]
    private static partial void LogAlreadySeeded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded demo data for {CustomerCount} customers")]
    private static partial void LogSeeded(ILogger logger, int customerCount);
}
