using System.Text.Json;
using Journal.Models;

namespace Journal.Data;

/// <summary>Writes and reads the whole journal as one JSON file. Settings and the PIN aren't included.</summary>
public sealed class BackupService(AppDatabase db)
{
    public const long MaxFileBytes = 500 * 1024 * 1024;
    private const string AppName = "EchoLog";
    private const int Version = 1;

    public sealed record BackupEntry(
        DateOnly Date, DateTime CreatedAt, DateTime UpdatedAt, string Title, string Content, string Mood,
        string? OtherMoods, string? Tags, string? Category, bool Favorite, IReadOnlyList<byte[]>? Photos);

    public sealed record BackupFile(string App, int Version, IReadOnlyList<BackupEntry> Entries);

    public sealed record RestoreResult(int Added, int AlreadyHere, int Invalid);

    public async Task WriteAsync(Stream output)
    {
        var photos = (await db.GetAllPhotosAsync()).ToLookup(p => DateOnly.FromDateTime(p.EntryDate), p => p.Data);
        var entries = (await db.GetEntriesAsync()).Select(e => new BackupEntry(
            e.Date, e.CreatedAt, e.UpdatedAt, e.Title, e.Content, e.PrimaryMood,
            e.SecondaryMoods, e.Tags, e.Category, e.IsFavorite, photos[e.Date].ToList())).ToList();

        await JsonSerializer.SerializeAsync(output, new BackupFile(AppName, Version, entries),
            new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Adds the days this journal doesn't have yet. Throws <see cref="InvalidDataException"/> for other files.</summary>
    public async Task<RestoreResult> RestoreAsync(Stream input)
    {
        BackupFile? file;
        try
        {
            file = await JsonSerializer.DeserializeAsync<BackupFile>(input);
        }
        catch (JsonException)
        {
            file = null;
        }

        if (file is not { App: AppName, Entries: not null })
            throw new InvalidDataException("This isn't an EchoLog backup.");
        if (file.Version > Version)
            throw new InvalidDataException("This backup was made by a newer version of EchoLog.");

        var valid = file.Entries.Where(e => e is not null).Select(e => (Entry: new JournalEntry
        {
            EntryDate = e.Date.ToDateTime(TimeOnly.MinValue),
            CreatedAt = e.CreatedAt,
            UpdatedAt = e.UpdatedAt,
            Title = string.IsNullOrWhiteSpace(e.Title) ? e.Date.ToString("D") : e.Title,
            Content = e.Content ?? "",
            PrimaryMood = e.Mood ?? "",
            SecondaryMoods = e.OtherMoods,
            Tags = e.Tags,
            Category = e.Category,
            IsFavorite = e.Favorite
        }, Photos: (IReadOnlyList<byte[]>)(e.Photos ?? []).Where(p => p is { Length: > 0 }).ToList()))
            .Where(x => !string.IsNullOrWhiteSpace(x.Entry.Content) && x.Entry.EntryDate.Year >= 1900)
            .ToList();

        var added = await db.ImportAsync(valid);
        return new RestoreResult(added, valid.Count - added, file.Entries.Count - valid.Count);
    }
}
