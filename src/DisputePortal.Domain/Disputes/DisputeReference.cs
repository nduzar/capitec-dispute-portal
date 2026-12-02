using System.Globalization;
using System.Security.Cryptography;

namespace DisputePortal.Domain.Disputes;

public static class DisputeReference
{
    // Excludes look-alike characters (0/O, 1/I/L) so references are easy to read out over the phone.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int SuffixLength = 5;

    public static string Generate(DateTimeOffset now) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"DSP-{now.UtcDateTime:yyMMdd}-{RandomNumberGenerator.GetString(Alphabet, SuffixLength)}");
}
