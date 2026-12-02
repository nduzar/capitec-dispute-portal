using System.Globalization;
using DisputePortal.Domain.Transactions;

namespace DisputePortal.Infrastructure.Persistence.Seeding;

/// <summary>
/// Generates a realistic, deterministic six-month ledger for a demo customer: salary, debit orders,
/// subscriptions, day-to-day card spend, transfers to savings, pending items and a few transactions
/// designed to exercise the dispute rules (a duplicate charge, an unrecognised online payment).
/// </summary>
internal sealed class DemoLedgerBuilder
{
    private const int HistoryDays = 180;

    private static readonly (string Name, TransactionCategory Category, TransactionChannel Channel, decimal Min, decimal Max, int Weight)[] Merchants =
    [
        ("Checkers", TransactionCategory.Groceries, TransactionChannel.Card, 85m, 1450m, 10),
        ("Pick n Pay", TransactionCategory.Groceries, TransactionChannel.Card, 70m, 1300m, 8),
        ("Woolworths Food", TransactionCategory.Groceries, TransactionChannel.Card, 60m, 900m, 6),
        ("Spar", TransactionCategory.Groceries, TransactionChannel.Card, 40m, 650m, 4),
        ("Engen", TransactionCategory.Fuel, TransactionChannel.Card, 300m, 1200m, 4),
        ("Shell", TransactionCategory.Fuel, TransactionChannel.Card, 300m, 1200m, 3),
        ("Uber Eats", TransactionCategory.Dining, TransactionChannel.Online, 95m, 420m, 4),
        ("Mr D Food", TransactionCategory.Dining, TransactionChannel.Online, 90m, 380m, 3),
        ("Nando's", TransactionCategory.Dining, TransactionChannel.Card, 120m, 450m, 2),
        ("Vida e Caffè", TransactionCategory.Dining, TransactionChannel.Card, 35m, 120m, 4),
        ("Takealot.com", TransactionCategory.Shopping, TransactionChannel.Online, 150m, 3200m, 2),
        ("Mr Price", TransactionCategory.Shopping, TransactionChannel.Card, 150m, 1200m, 2),
        ("Clicks", TransactionCategory.Health, TransactionChannel.Card, 60m, 650m, 2),
        ("Dis-Chem", TransactionCategory.Health, TransactionChannel.Card, 80m, 900m, 2),
        ("Uber", TransactionCategory.Transport, TransactionChannel.Online, 65m, 320m, 4),
        ("Bolt", TransactionCategory.Transport, TransactionChannel.Online, 55m, 260m, 2),
        ("Gautrain", TransactionCategory.Transport, TransactionChannel.Card, 45m, 160m, 2),
        ("Ster-Kinekor", TransactionCategory.Entertainment, TransactionChannel.Card, 90m, 380m, 1),
        ("Computicket", TransactionCategory.Entertainment, TransactionChannel.Online, 150m, 950m, 1),
    ];

    private readonly DemoCustomer _profile;
    private readonly Guid _everydayAccountId;
    private readonly Guid _savingsAccountId;
    private readonly DateTimeOffset _now;
    private readonly DateTime _today;
    private readonly Random _random;
    private readonly List<Transaction> _transactions = [];
    private int _sequence;

    public DemoLedgerBuilder(DemoCustomer profile, Guid everydayAccountId, Guid savingsAccountId, DateTimeOffset now)
    {
        _profile = profile;
        _everydayAccountId = everydayAccountId;
        _savingsAccountId = savingsAccountId;
        _now = now;
        _today = now.UtcDateTime.Date;
#pragma warning disable CA5394 // Deterministic pseudo-randomness is intended for reproducible demo data.
        _random = new Random(profile.RandomSeed);
#pragma warning restore CA5394
    }

    public IReadOnlyList<Transaction> Transactions => _transactions;

    public DemoLedgerBuilder AddRecurringActivity()
    {
        for (var monthOffset = -6; monthOffset <= 0; monthOffset++)
        {
            var month = new DateTime(_today.Year, _today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(monthOffset);

            Debit(month.AddDays(0).AddHours(4), "Virgin Active", "Virgin Active gym membership debit order", TransactionCategory.Health, TransactionChannel.DebitOrder, 649m);
            Debit(month.AddDays(0).AddHours(4).AddMinutes(5), "Discovery Insure", "Discovery Insure premium debit order", TransactionCategory.Insurance, TransactionChannel.DebitOrder, 1245.30m);
            Debit(month.AddDays(2).AddHours(5), "Vodacom", "Vodacom contract debit order", TransactionCategory.Utilities, TransactionChannel.DebitOrder, 499m);
            Debit(month.AddDays(4).AddHours(9), "Netflix", "Netflix.com subscription", TransactionCategory.Subscriptions, TransactionChannel.Online, 199m);
            Debit(month.AddDays(11).AddHours(9), "Spotify", "Spotify Premium subscription", TransactionCategory.Subscriptions, TransactionChannel.Online, 79.99m);
            Debit(month.AddDays(14).AddHours(6), "City Power", "City of Johannesburg prepaid electricity", TransactionCategory.Utilities, TransactionChannel.Online, 850m);

            Credit(_everydayAccountId, month.AddDays(24).AddHours(3), _profile.Employer, $"Salary: {_profile.Employer}", TransactionCategory.Income, TransactionChannel.Eft, _profile.MonthlySalary);

            var transferDate = month.AddDays(25).AddHours(7);
            Debit(transferDate, "Savings Pocket", "Transfer to Savings Pocket", TransactionCategory.Transfers, TransactionChannel.Internal, 2_500m);
            Credit(_savingsAccountId, transferDate, "Everyday Account", "Transfer from Everyday Account", TransactionCategory.Transfers, TransactionChannel.Internal, 2_500m);
            Credit(_savingsAccountId, month.AddDays(27).AddHours(1), "Interest", "Monthly interest", TransactionCategory.Income, TransactionChannel.Internal, 72.15m + monthOffset);
        }

        return this;
    }

    public DemoLedgerBuilder AddEverydaySpending()
    {
        var totalWeight = Merchants.Sum(m => m.Weight);

        for (var daysAgo = HistoryDays; daysAgo >= 2; daysAgo--)
        {
            var purchases = NextInt(0, 3); // 0–2 purchases a day
            for (var i = 0; i < purchases; i++)
            {
                var merchant = PickMerchant(totalWeight);
                var at = _today.AddDays(-daysAgo).AddHours(NextInt(5, 19)).AddMinutes(NextInt(0, 60));
                var description = merchant.Channel == TransactionChannel.Online
                    ? $"{merchant.Name} online purchase"
                    : $"{merchant.Name} card purchase";

                Debit(at, merchant.Name, description, merchant.Category, merchant.Channel, NextAmount(merchant.Min, merchant.Max));
            }

            if (daysAgo % 14 == 3)
            {
                Debit(_today.AddDays(-daysAgo).AddHours(15), "ATM Withdrawal", "Cash withdrawal: Sandton City ATM", TransactionCategory.Cash, TransactionChannel.Atm, 1_000m);
            }
        }

        return this;
    }

    /// <summary>Transactions deliberately shaped to demonstrate each adjudication path.</summary>
    public DemoLedgerBuilder AddDisputeScenarios()
    {
        // Charged twice within two minutes: a "Duplicate charge" dispute will be upheld.
        var duplicateAt = _today.AddDays(-18).AddHours(12).AddMinutes(2);
        Debit(duplicateAt, "Takealot.com", "Takealot.com online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 1_249m);
        Debit(duplicateAt.AddMinutes(2), "Takealot.com", "Takealot.com online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 1_249m);

        // An unfamiliar online payment: an "I didn't make this transaction" dispute will be upheld.
        Debit(_today.AddDays(-9).AddHours(1).AddMinutes(17), "PAYPAL *GLOBALTECHLTD", "PAYPAL *GLOBALTECHLTD online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 2_899m);

        // A large purchase outside the fast-track limit: a "Not received" dispute will be declined.
        Debit(_today.AddDays(-25).AddHours(10), "Hi-Fi Corporation", "Hi-Fi Corporation online purchase", TransactionCategory.Shopping, TransactionChannel.Online, 4_599m);

        // Too old to dispute (outside the 120-day window).
        Debit(_today.AddDays(-150).AddHours(10), "Builders Warehouse", "Builders Warehouse card purchase", TransactionCategory.Shopping, TransactionChannel.Card, 2_340.50m);

        return this;
    }

    public DemoLedgerBuilder AddPendingTransactions()
    {
        Add(_everydayAccountId, _now.AddMinutes(-45).UtcDateTime, "Woolworths Food", "Woolworths Food card purchase", TransactionCategory.Groceries, TransactionChannel.Card, TransactionDirection.Debit, 412.85m, TransactionStatus.Pending);
        Add(_everydayAccountId, _now.AddHours(-5).UtcDateTime, "Uber", "Uber trip", TransactionCategory.Transport, TransactionChannel.Online, TransactionDirection.Debit, 143.20m, TransactionStatus.Pending);
        return this;
    }

    public Transaction AddHistoric(int daysAgo, string merchant, string description, TransactionCategory category, TransactionChannel channel, decimal amount)
    {
        return Debit(_today.AddDays(-daysAgo).AddHours(11), merchant, description, category, channel, amount)
            ?? throw new InvalidOperationException("Historic transactions must be in the past.");
    }

    private Transaction? Debit(DateTime at, string merchant, string description, TransactionCategory category, TransactionChannel channel, decimal amount) =>
        Add(_everydayAccountId, at, merchant, description, category, channel, TransactionDirection.Debit, amount, TransactionStatus.Posted);

    private Transaction? Credit(Guid accountId, DateTime at, string merchant, string description, TransactionCategory category, TransactionChannel channel, decimal amount) =>
        Add(accountId, at, merchant, description, category, channel, TransactionDirection.Credit, amount, TransactionStatus.Posted);

    private Transaction? Add(
        Guid accountId, DateTime at, string merchant, string description, TransactionCategory category,
        TransactionChannel channel, TransactionDirection direction, decimal amount, TransactionStatus status)
    {
        var timestamp = new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc));
        if (timestamp > _now || timestamp < _now.AddDays(-HistoryDays - 10))
        {
            return null;
        }

        var reference = string.Create(CultureInfo.InvariantCulture, $"{_profile.ReferencePrefix}{timestamp:yyMMdd}{++_sequence:D5}");
        var usesCard = channel is TransactionChannel.Card or TransactionChannel.Online;

        var transaction = Transaction.Record(
            accountId, reference, merchant, description, category, channel, direction, amount, status, timestamp,
            usesCard ? _profile.CardLast4 : null);

        _transactions.Add(transaction);
        return transaction;
    }

    private (string Name, TransactionCategory Category, TransactionChannel Channel, decimal Min, decimal Max, int Weight) PickMerchant(int totalWeight)
    {
        var roll = NextInt(0, totalWeight);
        foreach (var merchant in Merchants)
        {
            if (roll < merchant.Weight)
            {
                return merchant;
            }

            roll -= merchant.Weight;
        }

        return Merchants[^1];
    }

#pragma warning disable CA5394 // Deterministic pseudo-randomness is intended for reproducible demo data.
    private int NextInt(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

    private decimal NextAmount(decimal min, decimal max) =>
        decimal.Round(min + ((max - min) * (decimal)_random.NextDouble()), 2);
#pragma warning restore CA5394
}
