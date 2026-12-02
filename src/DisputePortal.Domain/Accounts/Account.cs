using DisputePortal.Domain.Common;

namespace DisputePortal.Domain.Accounts;

public enum AccountType
{
    Transactional = 1,
    Savings = 2,
}

public sealed class Account : Entity
{
    private Account()
    {
    }

    public Guid CustomerId { get; private set; }

    public string AccountNumber { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public AccountType Type { get; private set; }

    public decimal Balance { get; private set; }

    public string Currency { get; private set; } = Money.DefaultCurrency;

    public string MaskedAccountNumber => $"•••• {AccountNumber[^4..]}";

    public static Account Open(Guid customerId, string accountNumber, string name, AccountType type, decimal openingBalance)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accountNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(accountNumber.Length, 4);
        Money.EnsureValidAmount(openingBalance, allowZero: true);

        return new Account
        {
            CustomerId = customerId,
            AccountNumber = accountNumber,
            Name = name,
            Type = type,
            Balance = openingBalance,
        };
    }

    public void Credit(decimal amount)
    {
        Money.EnsureValidAmount(amount);
        Balance += amount;
    }

    /// <summary>Posts a debit. Overdraft limits are out of scope, so the balance may go negative.</summary>
    public void Debit(decimal amount)
    {
        Money.EnsureValidAmount(amount);
        Balance -= amount;
    }
}
