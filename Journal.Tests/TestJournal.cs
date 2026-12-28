using Journal.Data;
using Journal.Models;

// Closing the databases after a test closes them for every test.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Journal.Tests;

/// <summary>A clock the tests can move.</summary>
public sealed class TestClock(DateTime now) : TimeProvider
{
    public DateTime Now { get; set; } = now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
}

/// <summary>An empty journal in a temporary file. It's midday on 15 June 2026.</summary>
public abstract class TestJournal : IDisposable
{
    protected static readonly DateOnly Today = new(2026, 6, 15);

    private readonly List<string> _files = [];
    protected TestClock Clock { get; } = new(new DateTime(2026, 6, 15, 12, 0, 0));
    protected AppDatabase Db { get; }

    protected TestJournal() => Db = NewDatabase();

    protected AppDatabase NewDatabase()
    {
        _files.Add(Path.GetTempFileName());
        return new AppDatabase(_files[^1], Clock);
    }

    protected static JournalEntry Entry(DateOnly date, string content = "Some words", string mood = "Happy", string? tags = null) =>
        new() { EntryDate = date.ToDateTime(TimeOnly.MinValue), Content = content, PrimaryMood = mood, Tags = tags };

    public void Dispose()
    {
        SQLite.SQLiteAsyncConnection.ResetPool(); // Windows can't delete a file that's still open.
        foreach (var file in _files)
            File.Delete(file);
        GC.SuppressFinalize(this);
    }
}
