namespace Journal.Models;

/// <summary>Reads and writes the comma-separated lists stored in mood and tag columns.</summary>
public static class TextList
{
    public static List<string> Parse(string? value) =>
        (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static string Format(IEnumerable<string> items) => string.Join(", ", items);
}
