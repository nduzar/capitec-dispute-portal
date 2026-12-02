namespace DisputePortal.Application.Common;

internal static class SearchPattern
{
    public const string EscapeCharacter = "\\";

    /// <summary>
    /// Builds a SQL LIKE "contains" pattern, escaping wildcard characters in user input so a search for
    /// "50%" matches the literal text rather than everything starting with "50".
    /// </summary>
    public static string Contains(string term)
    {
        var escaped = term.Trim()
            .Replace(EscapeCharacter, EscapeCharacter + EscapeCharacter, StringComparison.Ordinal)
            .Replace("%", EscapeCharacter + "%", StringComparison.Ordinal)
            .Replace("_", EscapeCharacter + "_", StringComparison.Ordinal);

        return $"%{escaped}%";
    }
}
