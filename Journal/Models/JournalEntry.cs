using SQLite;

namespace Journal.Models;

public class JournalEntry
{
    public int Id { get; set; }

    public DateTime EntryDate { get; set; }

    public string Content { get; set; } = string.Empty;

    public string PrimaryMood { get; set; } = string.Empty;

    // Stored as comma-separated values
    public string Tags { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}