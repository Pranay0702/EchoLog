using SQLite;

namespace Journal.Models;

public class JournalEntry
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed, Unique]
    public DateTime EntryDate { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string Title { get; set; } = "";
    public string Content { get; set; } = "";

    public string PrimaryMood { get; set; } = "";
    public string? SecondaryMoods { get; set; }

    public string? Tags { get; set; }
    public string? Category { get; set; }

    public int WordCount => 
        string.IsNullOrWhiteSpace(Content) ? 0 : Content.Split(' ').Length;
}
