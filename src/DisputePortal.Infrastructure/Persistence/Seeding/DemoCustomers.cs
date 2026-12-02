namespace DisputePortal.Infrastructure.Persistence.Seeding;

public sealed record DemoCustomer(
    string FirstName,
    string LastName,
    string Email,
    string EverydayAccountNumber,
    string SavingsAccountNumber,
    string CardLast4,
    string Employer,
    decimal MonthlySalary,
    int RandomSeed,
    string ReferencePrefix);

/// <summary>Fictitious demo customers (example.com addresses are reserved and never deliverable).</summary>
public static class DemoCustomers
{
    public const string Password = "Passw0rd!";

    public static readonly DemoCustomer Thandi = new(
        "Thandi", "Mokoena", "thandi.mokoena@example.com",
        "10523344881", "10523344899", "4821", "Ubuntu Digital (Pty) Ltd", 32_500m, 11, "A");

    public static readonly DemoCustomer Johan = new(
        "Johan", "van der Merwe", "johan.vandermerwe@example.com",
        "20418877120", "20418877138", "7390", "Karoo Engineering", 41_200m, 23, "B");

    public static readonly DemoCustomer Ayesha = new(
        "Ayesha", "Patel", "ayesha.patel@example.com",
        "30977110452", "30977110460", "1164", "Coastal Health Group", 27_800m, 37, "C");

    public static IReadOnlyList<DemoCustomer> All { get; } = [Thandi, Johan, Ayesha];
}
