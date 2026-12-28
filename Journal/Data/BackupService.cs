using System.Security.Cryptography;
using System.Text.Json;
using Journal.Models;

namespace Journal.Data;

/// <summary>The backup needs a password, or the one given is wrong.</summary>
public sealed class BackupPasswordException(string message) : Exception(message);

/// <summary>
/// Writes and reads the whole journal as one JSON file. Settings and the PIN aren't included.
/// With a password, the file holds the same JSON encrypted.
/// </summary>
public sealed class BackupService(AppDatabase db)
{
    public const long MaxFileBytes = 500 * 1024 * 1024;
    private const string AppName = "EchoLog";
    private const int PlainVersion = 1;
    private const int EncryptedVersion = 2;
    private const string Purpose = "backup";

    public sealed record BackupEntry(
        DateOnly Date, DateTime CreatedAt, DateTime UpdatedAt, string Title, string Content, string Mood,
        string? OtherMoods, string? Tags, string? Category, bool Favorite, IReadOnlyList<byte[]>? Photos);

    public sealed record BackupFile(string App, int Version, IReadOnlyList<BackupEntry>? Entries,
        byte[]? Salt = null, int Iterations = 0, byte[]? Encrypted = null);

    public sealed record RestoreResult(int Added, int AlreadyHere, int Invalid);

    public async Task WriteAsync(Stream output, string? password = null)
    {
        var stored = await db.GetEntriesAsync();
        var photos = await db.GetPhotosAsync(stored);
        var entries = stored.Select(e => new BackupEntry(
            e.Date, e.CreatedAt, e.UpdatedAt, e.Title, e.Content, e.PrimaryMood,
            e.SecondaryMoods, e.Tags, e.Category, e.IsFavorite, photos[e.Date].ToList())).ToList();

        var file = new BackupFile(AppName, PlainVersion, entries);
        if (!string.IsNullOrEmpty(password))
        {
            var salt = JournalCipher.NewSalt();
            var key = await JournalCipher.DeriveKeyAsync(password, salt, JournalCipher.Iterations);
            var json = JsonSerializer.SerializeToUtf8Bytes(file, JournalJson.Default.BackupFile);
            file = new BackupFile(AppName, EncryptedVersion, null, salt, JournalCipher.Iterations, JournalCipher.Seal(key, json, Purpose));
        }
        await JsonSerializer.SerializeAsync(output, file, JournalJson.Default.BackupFile);
    }

    /// <summary>
    /// Adds the days this journal doesn't have yet. Throws <see cref="InvalidDataException"/> for other files
    /// and <see cref="BackupPasswordException"/> when a password is needed.
    /// </summary>
    public async Task<RestoreResult> RestoreAsync(Stream input, string? password = null)
    {
        BackupFile? file;
        try
        {
            file = await JsonSerializer.DeserializeAsync(input, JournalJson.Default.BackupFile);
        }
        catch (JsonException)
        {
            file = null;
        }

        if (file is { App: AppName, Version: > EncryptedVersion })
            throw new InvalidDataException("This backup was made by a newer version of EchoLog.");
        if (file is { App: AppName, Encrypted: not null, Salt: not null })
            file = await DecryptAsync(file, password);
        if (file is not { App: AppName, Entries: not null })
            throw new InvalidDataException("This isn't an EchoLog backup.");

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

    private static async Task<BackupFile?> DecryptAsync(BackupFile file, string? password)
    {
        if (string.IsNullOrEmpty(password))
            throw new BackupPasswordException("This backup has a password.");
        try
        {
            var key = await JournalCipher.DeriveKeyAsync(password, file.Salt!, file.Iterations);
            return JsonSerializer.Deserialize(JournalCipher.Open(key, file.Encrypted!, Purpose), JournalJson.Default.BackupFile);
        }
        catch (CryptographicException)
        {
            throw new BackupPasswordException("That password doesn't open this backup.");
        }
    }
}
