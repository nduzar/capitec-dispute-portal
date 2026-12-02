using System.Globalization;

namespace DisputePortal.Application.Common;

internal static class Formatting
{
    /// <summary>South African display convention for customer-facing messages, e.g. "R 1 249.00".</summary>
    public static string Rand(decimal amount)
    {
        var grouped = amount.ToString("#,0.00", CultureInfo.InvariantCulture).Replace(',', ' ');
        return $"R {grouped}";
    }
}
