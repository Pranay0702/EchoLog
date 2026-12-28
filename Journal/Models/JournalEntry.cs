using SQLite;

namespace Journal.Models;

public class JournalEntry
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    // [Unique] already creates an index. Adding [Indexed] as well makes sqlite-net throw on startup.
    [Unique]
    public DateTime EntryDate { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string Title { get; set; } = "";
    public string Content { get; set; } = "";

    public string PrimaryMood { get; set; } = "";
    public string? SecondaryMoods { get; set; }

    public string? Tags { get; set; }
    public string? Category { get; set; }
    public bool IsFavorite { get; set; }

    /// <summary>Everything above except the dates, encrypted. Only set in the database, where the rest is then empty.</summary>
    public byte[]? Sealed { get; set; }

    [Ignore]
    public DateOnly Date => DateOnly.FromDateTime(EntryDate);

    [Ignore]
    public int WordCount =>
        (Content ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
}
