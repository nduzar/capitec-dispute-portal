namespace DisputePortal.Domain.Common;

/// <summary>
/// Monetary rules for a single-currency (ZAR) ledger. Amounts are always positive with at most
/// two decimal places; direction (debit/credit) is modelled explicitly rather than with a sign.
/// </summary>
public static class Money
{
    public const string DefaultCurrency = "ZAR";

    public static void EnsureValidAmount(decimal amount, bool allowZero = false)
    {
        if (amount < 0 || (!allowZero && amount == 0))
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount must be positive.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount cannot have more than two decimal places.");
        }
    }
}
