using Journal.Models;
using SQLite;

namespace Journal.Data;

public sealed class AppDatabase
{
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

    /// <summary>Size of the journal file on this device.</summary>
    public long SizeInBytes => File.Exists(_path) ? new FileInfo(_path).Length : 0;

    private async Task CreateTablesAsync()
    {
        await _database.CreateTableAsync<JournalEntry>();
        await _database.CreateTableAsync<UserSettings>();
        await _database.CreateTableAsync<Photo>();
    }

    public async Task<List<JournalEntry>> GetEntriesAsync()
    {
        await _ready.Value;
        return await _database.Table<JournalEntry>()
            .OrderByDescending(e => e.EntryDate)
            .ToListAsync();
    }

    public async Task<List<JournalEntry>> GetEntriesInRangeAsync(DateOnly from, DateOnly toInclusive)
    {
        await _ready.Value;
        var start = from.ToDateTime(TimeOnly.MinValue);
        var endExclusive = toInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate >= start && e.EntryDate < endExclusive)
            .OrderBy(e => e.EntryDate)
            .ToListAsync();
    }

    public async Task<JournalEntry?> GetEntryByDateAsync(DateOnly date)
    {
        await _ready.Value;
        var day = date.ToDateTime(TimeOnly.MinValue);
        return await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate == day)
            .FirstOrDefaultAsync();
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
            await _database.InsertAsync(entry);
        else
            await _database.UpdateAsync(entry);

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
        await _database.ExecuteAsync("UPDATE JournalEntry SET IsFavorite = ? WHERE Id = ?", favorite, entry.Id);
        entry.IsFavorite = favorite;
    }

    public async Task<List<Photo>> GetPhotosAsync(DateOnly date)
    {
        await _ready.Value;
        var day = date.ToDateTime(TimeOnly.MinValue);
        return await _database.Table<Photo>().Where(p => p.EntryDate == day).OrderBy(p => p.Id).ToListAsync();
    }

    public async Task<Photo> AddPhotoAsync(DateOnly date, byte[] jpeg)
    {
        CheckWritable(date);
        if ((await GetPhotosAsync(date)).Count >= EntryRules.MaxPhotos)
            throw new EntryRuleException($"Entries can have up to {EntryRules.MaxPhotos} photos.");

        var photo = new Photo { EntryDate = date.ToDateTime(TimeOnly.MinValue), Data = jpeg };
        await _database.InsertAsync(photo);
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

    public async Task<List<Photo>> GetAllPhotosAsync()
    {
        await _ready.Value;
        return await _database.Table<Photo>().ToListAsync();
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
                db.Insert(entry);
                foreach (var data in photos)
                    db.Insert(new Photo { EntryDate = day, Data = data });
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
