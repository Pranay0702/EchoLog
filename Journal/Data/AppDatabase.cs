using System.Text.Json;
using Journal.Models;
using SQLite;

namespace Journal.Data;

/// <summary>
/// The journal file. With a PIN set, what entries and photos contain is encrypted here on the way in
/// and decrypted on the way out. Dates and settings stay readable, because they're needed before unlocking.
/// </summary>
public sealed class AppDatabase
{
    public sealed record EntrySecrets(
        string Title, string Content, string PrimaryMood, string? SecondaryMoods, string? Tags, string? Category, bool IsFavorite);

    private readonly SQLiteAsyncConnection _database;
    private readonly Lazy<Task> _ready;
    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _settingsLock = new(1);

    public AppDatabase(string dbPath, TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _path = dbPath;
        _database = new SQLiteAsyncConnection(dbPath);
        _ready = new Lazy<Task>(CreateTablesAsync);
    }

    /// <summary>The key entries are encrypted with. Null without a PIN, or before unlocking.</summary>
    public byte[]? Key { get; private set; }

    /// <summary>Makes encrypted entries readable until the app closes.</summary>
    public void Unlock(byte[] key) => Key = key;

    /// <summary>Size of the journal file on this device.</summary>
    public long SizeInBytes => File.Exists(_path) ? new FileInfo(_path).Length : 0;

    private async Task CreateTablesAsync()
    {
        await _database.CreateTableAsync<JournalEntry>();
        await _database.CreateTableAsync<UserSettings>();
        await _database.CreateTableAsync<Photo>();
        // Overwrites what's deleted or replaced, so no readable text stays behind in the file.
        await _database.ExecuteScalarAsync<int>("PRAGMA secure_delete = ON");
    }

    /// <summary>
    /// Encrypts everything with a new key, or decrypts it when the key is null.
    /// The settings change in the same transaction, so the journal and its PIN always match.
    /// </summary>
    public async Task ChangeKeyAsync(byte[]? key, Action<UserSettings> change)
    {
        await _ready.Value;
        await _settingsLock.WaitAsync();
        try
        {
            var settings = await GetSettingsAsync();
            change(settings);
            settings.Id = 1;
            await _database.RunInTransactionAsync(db =>
            {
                foreach (var entry in db.Table<JournalEntry>().ToList())
                    db.Update(Seal(Open(entry), key));
                foreach (var row in db.Query<Photo>("SELECT Id FROM Photo")) // One at a time, to save memory.
                    db.Update(Seal(Open(db.Get<Photo>(row.Id)), key));
                db.InsertOrReplace(settings);
            });
            Key = key;
        }
        finally
        {
            _settingsLock.Release();
        }

        try
        {
            await _database.ExecuteAsync("VACUUM"); // Clears leftovers from before secure_delete was on.
        }
        catch (SQLiteException)
        {
            // Needs free disk space. The journal itself is already converted.
        }
    }

    private static string Purpose(DateTime day) => $"{day:yyyy-MM-dd}";

    private byte[] OpenBytes(byte[] value, DateTime day) =>
        JournalCipher.Open(Key ?? throw new InvalidOperationException("The journal is locked."), value, Purpose(day));

    private JournalEntry Open(JournalEntry entry)
    {
        if (entry.Sealed is null)
            return entry;
        var s = JsonSerializer.Deserialize(OpenBytes(entry.Sealed, entry.EntryDate), JournalJson.Default.EntrySecrets)!;
        (entry.Title, entry.Content, entry.PrimaryMood, entry.SecondaryMoods) = (s.Title, s.Content, s.PrimaryMood, s.SecondaryMoods);
        (entry.Tags, entry.Category, entry.IsFavorite, entry.Sealed) = (s.Tags, s.Category, s.IsFavorite, null);
        return entry;
    }

    private Photo Open(Photo photo)
    {
        if (photo.IsSealed)
            (photo.Data, photo.IsSealed) = (OpenBytes(photo.Data, photo.EntryDate), false);
        return photo;
    }

    // These return copies, because the page keeps using the readable one.
    private static JournalEntry Seal(JournalEntry e, byte[]? key)
    {
        if (key is null)
            return e;
        var secrets = new EntrySecrets(e.Title, e.Content, e.PrimaryMood, e.SecondaryMoods, e.Tags, e.Category, e.IsFavorite);
        return new JournalEntry
        {
            Id = e.Id, EntryDate = e.EntryDate, CreatedAt = e.CreatedAt, UpdatedAt = e.UpdatedAt,
            Sealed = JournalCipher.Seal(key, JsonSerializer.SerializeToUtf8Bytes(secrets, JournalJson.Default.EntrySecrets), Purpose(e.EntryDate))
        };
    }

    private static Photo Seal(Photo p, byte[]? key) => key is null ? p
        : new Photo { Id = p.Id, EntryDate = p.EntryDate, IsSealed = true, Data = JournalCipher.Seal(key, p.Data, Purpose(p.EntryDate)) };

    private void Insert(SQLiteConnection db, JournalEntry entry)
    {
        CheckUnlocked(db);
        var row = Seal(entry, Key);
        db.Insert(row);
        entry.Id = row.Id;
    }

    private void Insert(SQLiteConnection db, Photo photo)
    {
        CheckUnlocked(db);
        var row = Seal(photo, Key);
        db.Insert(row);
        photo.Id = row.Id;
    }

    // Without this, anything saved while locked would be stored as readable text.
    private void CheckUnlocked(SQLiteConnection db)
    {
        if (Key is null && db.Find<UserSettings>(1) is { PinKeyBase64: not null })
            throw new InvalidOperationException("The journal is locked.");
    }

    /// <summary>Works while the journal is locked.</summary>
    public async Task<bool> HasEntryAsync(DateOnly date)
    {
        await _ready.Value;
        var day = date.ToDateTime(TimeOnly.MinValue);
        return await _database.Table<JournalEntry>().Where(e => e.EntryDate == day).CountAsync() > 0;
    }

    public async Task<List<JournalEntry>> GetEntriesAsync()
    {
        await _ready.Value;
        return (await _database.Table<JournalEntry>()
            .OrderByDescending(e => e.EntryDate)
            .ToListAsync()).ConvertAll(Open);
    }

    public async Task<List<JournalEntry>> GetEntriesInRangeAsync(DateOnly from, DateOnly toInclusive)
    {
        await _ready.Value;
        var start = from.ToDateTime(TimeOnly.MinValue);
        var endExclusive = toInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return (await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate >= start && e.EntryDate < endExclusive)
            .OrderBy(e => e.EntryDate)
            .ToListAsync()).ConvertAll(Open);
    }

    public async Task<JournalEntry?> GetEntryByDateAsync(DateOnly date)
    {
        await _ready.Value;
        var day = date.ToDateTime(TimeOnly.MinValue);
        return await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate == day)
            .FirstOrDefaultAsync() is { } entry ? Open(entry) : null;
    }

    /// <summary>
    /// Creates or updates the single entry for the draft's date and returns the stored row.
    /// Throws <see cref="EntryRuleException"/> when the day is locked or the entry breaks a rule.
    /// </summary>
    public async Task<JournalEntry> SaveEntryAsync(JournalEntry draft)
    {
        if ((EntryRules.WhyLocked(draft.Date, _time.GetLocalNow().DateTime) ?? EntryRules.Problem(draft)) is { } problem)
            throw new EntryRuleException(problem);

        var existing = await GetEntryByDateAsync(draft.Date);
        var now = _time.GetUtcNow().UtcDateTime;
        var entry = existing ?? new JournalEntry
        {
            EntryDate = draft.EntryDate.Date,
            CreatedAt = now
        };

        entry.UpdatedAt = now;
        entry.Title = string.IsNullOrWhiteSpace(draft.Title) ? draft.Date.ToString("D") : draft.Title.Trim();
        entry.Content = draft.Content ?? string.Empty;
        entry.PrimaryMood = draft.PrimaryMood;
        entry.SecondaryMoods = TextList.Format(TextList.Parse(draft.SecondaryMoods));
        entry.Category = string.IsNullOrWhiteSpace(draft.Category) ? null : draft.Category.Trim();
        entry.Tags = TextList.Format(TextList.Parse(draft.Tags));
        entry.IsFavorite = draft.IsFavorite;

        if (existing is null)
            await _database.RunInTransactionAsync(db => Insert(db, entry));
        else
            await _database.UpdateAsync(Seal(entry, Key));

        return entry;
    }

    public async Task DeleteEntryAsync(JournalEntry entry)
    {
        await _ready.Value;
        var day = entry.EntryDate;
        await _database.RunInTransactionAsync(db =>
        {
            db.Delete(entry);
            db.Table<Photo>().Delete(p => p.EntryDate == day);
        });
    }

    /// <summary>Favourites don't change what was written, so locked days can be marked too.</summary>
    public async Task SetFavoriteAsync(JournalEntry entry, bool favorite)
    {
        await _ready.Value;
        // Reads the stored entry again, so changes that aren't saved yet stay out.
        if (await GetEntryByDateAsync(entry.Date) is { } stored)
        {
            stored.IsFavorite = favorite;
            await _database.UpdateAsync(Seal(stored, Key));
        }
        entry.IsFavorite = favorite;
    }

    public async Task<List<Photo>> GetPhotosAsync(DateOnly date)
    {
        await _ready.Value;
        var day = date.ToDateTime(TimeOnly.MinValue);
        return (await _database.Table<Photo>().Where(p => p.EntryDate == day).OrderBy(p => p.Id).ToListAsync()).ConvertAll(Open);
    }

    public async Task<Photo> AddPhotoAsync(DateOnly date, byte[] jpeg)
    {
        CheckWritable(date);
        if ((await GetPhotosAsync(date)).Count >= EntryRules.MaxPhotos)
            throw new EntryRuleException($"Entries can have up to {EntryRules.MaxPhotos} photos.");

        var photo = new Photo { EntryDate = date.ToDateTime(TimeOnly.MinValue), Data = jpeg };
        await _database.RunInTransactionAsync(db => Insert(db, photo));
        return photo;
    }

    public async Task DeletePhotoAsync(Photo photo)
    {
        await _ready.Value;
        CheckWritable(DateOnly.FromDateTime(photo.EntryDate));
        await _database.DeleteAsync(photo);
    }

    private void CheckWritable(DateOnly date)
    {
        if (EntryRules.WhyLocked(date, _time.GetLocalNow().DateTime) is { } locked)
            throw new EntryRuleException(locked);
    }

    public async Task<ILookup<DateOnly, byte[]>> GetPhotosAsync(IEnumerable<JournalEntry> entries)
    {
        var photos = new List<Photo>();
        foreach (var entry in entries)
            photos.AddRange(await GetPhotosAsync(entry.Date));
        return photos.ToLookup(p => DateOnly.FromDateTime(p.EntryDate), p => p.Data);
    }

    /// <summary>
    /// Adds entries from a backup. Days that already have an entry are left alone.
    /// Returns how many were added. This is the only way to add past days.
    /// </summary>
    public async Task<int> ImportAsync(IEnumerable<(JournalEntry Entry, IReadOnlyList<byte[]> Photos)> items)
    {
        await _ready.Value;
        var added = 0;
        await _database.RunInTransactionAsync(db =>
        {
            foreach (var (entry, photos) in items)
            {
                var day = entry.EntryDate.Date;
                if (db.Table<JournalEntry>().Count(e => e.EntryDate == day) > 0)
                    continue;

                (entry.Id, entry.EntryDate) = (0, day);
                Insert(db, entry);
                foreach (var data in photos)
                    Insert(db, new Photo { EntryDate = day, Data = data });
                added++;
            }
        });
        return added;
    }

    public async Task<UserSettings> GetSettingsAsync()
    {
        await _ready.Value;
        return await _database.FindAsync<UserSettings>(1) ?? new UserSettings();
    }

    /// <summary>Changes the saved settings. One change runs at a time, so none is lost.</summary>
    public async Task<UserSettings> UpdateSettingsAsync(Action<UserSettings> change)
    {
        await _settingsLock.WaitAsync();
        try
        {
            var settings = await GetSettingsAsync();
            change(settings);
            settings.Id = 1;
            await _database.InsertOrReplaceAsync(settings);
            return settings;
        }
        finally
        {
            _settingsLock.Release();
        }
    }
}
