using Journal.Models;
using SQLite;

namespace Journal.Data;

public sealed class AppDatabase
{
    private readonly SQLiteAsyncConnection _database;
    private readonly Lazy<Task> _ready;
    private readonly string _path;

    public AppDatabase(string dbPath)
    {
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

    /// <summary>Creates or updates the single entry for the draft's date and returns the stored row.</summary>
    public async Task<JournalEntry> SaveEntryAsync(JournalEntry draft)
    {
        var existing = await GetEntryByDateAsync(draft.Date);
        var now = DateTime.UtcNow;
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

        if (existing is null)
            await _database.InsertAsync(entry);
        else
            await _database.UpdateAsync(entry);

        return entry;
    }

    public async Task DeleteEntryAsync(JournalEntry entry)
    {
        await _ready.Value;
        await _database.DeleteAsync(entry);
    }

    public async Task<UserSettings> GetSettingsAsync()
    {
        await _ready.Value;
        return await _database.FindAsync<UserSettings>(1) ?? new UserSettings();
    }

    public async Task SaveSettingsAsync(UserSettings settings)
    {
        await _ready.Value;
        settings.Id = 1;
        await _database.InsertOrReplaceAsync(settings);
    }
}
