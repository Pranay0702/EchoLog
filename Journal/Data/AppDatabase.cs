using SQLite;
using Journal.Models;

namespace Journal.Data;

public class AppDatabase
{
    private readonly SQLiteAsyncConnection _database;

    public AppDatabase(string dbPath)
    {
        _database = new SQLiteAsyncConnection(dbPath);
        _database.CreateTableAsync<JournalEntry>().Wait();
        _database.CreateTableAsync<UserSettings>().Wait();
    }

    public Task<List<JournalEntry>> GetEntriesAsync()
    {
        return _database
            .Table<JournalEntry>()
            .OrderByDescending(e => e.EntryDate)
            .ToListAsync();
    }

    public Task<List<JournalEntry>> GetEntriesInRangeAsync(DateOnly from, DateOnly toInclusive)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var endExclusive = toInclusive.AddDays(1).ToDateTime(TimeOnly.MinValue);

        return _database.Table<JournalEntry>()
            .Where(e => e.EntryDate >= start && e.EntryDate < endExclusive)
            .OrderByDescending(e => e.EntryDate)
            .ToListAsync();
    }

    public async Task<JournalEntry?> GetEntryByDateAsync(DateOnly date)
    {
        var dt = date.ToDateTime(TimeOnly.MinValue);
        var entry = await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate == dt)
            .FirstOrDefaultAsync();
        return entry;
    }

    // Backwards-compatible helper (used by older UI code).
    public async Task<int> AddEntryAsync(JournalEntry entry)
    {
        var now = DateTime.UtcNow;
        entry.EntryDate = entry.EntryDate.Date;
        if (entry.CreatedAt == default)
            entry.CreatedAt = now;
        entry.UpdatedAt = now;

        return await _database.InsertAsync(entry);
    }

    public async Task<int> UpdateEntryAsync(JournalEntry entry)
    {
        entry.EntryDate = entry.EntryDate.Date;
        entry.UpdatedAt = DateTime.UtcNow;
        return await _database.UpdateAsync(entry);
    }

    public async Task<JournalEntry> SaveDailyEntryAsync(
        DateOnly date,
        string? title,
        string? content,
        string primaryMood,
        IReadOnlyList<string> secondaryMoods,
        IReadOnlyList<string> tags)
    {
        var dt = date.ToDateTime(TimeOnly.MinValue);
        var existing = await _database.Table<JournalEntry>()
            .Where(e => e.EntryDate == dt)
            .FirstOrDefaultAsync();

        var now = DateTime.UtcNow;

        if (existing is null)
        {
            var entry = new JournalEntry
            {
                EntryDate = dt,
                CreatedAt = now,
                UpdatedAt = now,
                Title = string.IsNullOrWhiteSpace(title) ? date.ToString("D") : title.Trim(),
                Content = content ?? string.Empty,
                PrimaryMood = primaryMood,
                SecondaryMoods = string.Join(", ", secondaryMoods.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()),
                Tags = string.Join(", ", tags.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct())
            };

            await _database.InsertAsync(entry);
            return entry;
        }

        existing.UpdatedAt = now;
        existing.Title = string.IsNullOrWhiteSpace(title) ? existing.Title : title.Trim();
        existing.Content = content ?? string.Empty;
        existing.PrimaryMood = primaryMood;
        existing.SecondaryMoods = string.Join(", ", secondaryMoods.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
        existing.Tags = string.Join(", ", tags.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());

        await _database.UpdateAsync(existing);
        return existing;
    }

    public Task<int> DeleteEntryAsync(JournalEntry entry) => _database.DeleteAsync(entry);

    public async Task<int> DeleteEntryByDateAsync(DateOnly date)
    {
        var existing = await GetEntryByDateAsync(date);
        if (existing is null)
            return 0;
        return await _database.DeleteAsync(existing);
    }

    public async Task<List<string>> GetAllTagsAsync()
    {
        var entries = await _database.Table<JournalEntry>().ToListAsync();
        return entries
            .SelectMany(e => (e.Tags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Select(t => t.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t)
            .ToList();
    }

    public async Task<UserSettings> GetSettingsAsync()
    {
        var settings = await _database.Table<UserSettings>().Where(s => s.Id == 1).FirstOrDefaultAsync();
        if (settings is not null)
            return settings;

        settings = new UserSettings { Id = 1 };
        await _database.InsertAsync(settings);
        return settings;
    }

    public Task<int> UpsertSettingsAsync(UserSettings settings)
    {
        settings.Id = 1;
        return _database.InsertOrReplaceAsync(settings);
    }
}