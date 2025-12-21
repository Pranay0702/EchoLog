using SQLite;
using Journal.Models;

namespace Journal.Data;

public class AppDatabase
{
    private readonly SQLiteAsyncConnection _db;

    public AppDatabase(string dbPath)
    {
        _db = new SQLiteAsyncConnection(dbPath);
        _db.CreateTableAsync<JournalEntry>().Wait();
    }

    public Task<List<JournalEntry>> GetEntriesAsync()
        => _db.Table<JournalEntry>()
            .OrderByDescending(e => e.EntryDate)
            .ToListAsync();

    public Task<int> AddEntryAsync(JournalEntry entry)
    {
        entry.CreatedAt = DateTime.Now;
        entry.UpdatedAt = DateTime.Now;
        return _db.InsertAsync(entry);
    }

    public Task<int> DeleteEntryAsync(JournalEntry entry)
        => _db.DeleteAsync(entry);
}