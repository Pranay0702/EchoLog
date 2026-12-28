using System.Text;
using Journal.Data;
using Journal.Models;
using Journal.Services;

namespace Journal.Tests;

public class JournalTests : TestJournal
{
    private static IEnumerable<JournalEntry> On(params int[] daysAgo) => daysAgo.Select(d => Entry(Today.AddDays(-d)));

    [Theory]
    [InlineData(new int[0], 0, 0)]
    [InlineData(new[] { 0, 1, 2 }, 3, 3)]
    [InlineData(new[] { 1, 2 }, 2, 2)]           // today isn't over yet
    [InlineData(new[] { 2, 3, 4 }, 0, 3)]
    [InlineData(new[] { 0, 5, 6, 7, 8 }, 1, 4)]
    [InlineData(new[] { -1, 0 }, 1, 1)]          // future days don't count
    public void Streaks(int[] daysAgo, int current, int longest)
    {
        var streak = new StreakService().Calculate(On(daysAgo), Today);
        Assert.Equal((current, longest), (streak.CurrentStreakDays, streak.LongestStreakDays));
    }

    [Fact]
    public async Task A_backup_brings_everything_back()
    {
        var entry = Entry(Today, "Ünïcode & \"quotes\" 😊", "Calm", "Study, Friends");
        (entry.Title, entry.Category, entry.SecondaryMoods, entry.IsFavorite) = ("Title", "Personal", "Happy", true);
        await Db.SaveEntryAsync(entry);
        await Db.AddPhotoAsync(Today, [0xFF, 0xD8, 7]);
        using var file = new MemoryStream();
        await new BackupService(Db).WriteAsync(file);

        var other = NewDatabase();
        file.Position = 0;
        Assert.Equal(new(1, 0, 0), await new BackupService(other).RestoreAsync(file));
        var restored = (await other.GetEntryByDateAsync(Today))!;
        Assert.Equal((entry.Title, entry.Content, "Calm", "Happy", entry.Tags, "Personal", true),
            (restored.Title, restored.Content, restored.PrimaryMood, restored.SecondaryMoods, restored.Tags, restored.Category, restored.IsFavorite));
        Assert.Equal(new byte[] { 0xFF, 0xD8, 7 }, Assert.Single(await other.GetPhotosAsync(Today)).Data);
    }

    [Fact]
    public async Task Restoring_never_changes_days_already_written()
    {
        await Db.SaveEntryAsync(Entry(Today, "Backed up"));
        using var file = new MemoryStream();
        await new BackupService(Db).WriteAsync(file);
        await Db.SaveEntryAsync(Entry(Today, "Newer"));

        file.Position = 0;
        Assert.Equal(new(0, 1, 0), await new BackupService(Db).RestoreAsync(file));
        Assert.Equal("Newer", (await Db.GetEntryByDateAsync(Today))!.Content);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"App":"Other","Version":1,"Entries":[]}""")]
    [InlineData("""{"App":"EchoLog","Version":99,"Entries":[]}""")]
    public async Task Other_files_are_refused(string text) =>
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            new BackupService(Db).RestoreAsync(new MemoryStream(Encoding.UTF8.GetBytes(text))));

    [Fact]
    public async Task Settings_changed_together_are_all_kept()
    {
        await Task.WhenAll(
            Db.UpdateSettingsAsync(s => s.Theme = "dark"),
            Db.UpdateSettingsAsync(s => s.PageSize = 20),
            Db.UpdateSettingsAsync(s => s.WeeklyGoal = 3));
        var settings = await Db.GetSettingsAsync();
        Assert.Equal(("dark", 20, 3), (settings.Theme, settings.PageSize, settings.WeeklyGoal));
    }

    [Fact]
    public void Reminders_skip_today_once_written_or_past()
    {
        var noon = Today.ToDateTime(new TimeOnly(12, 0));
        var evening = new TimeOnly(20, 0);
        Assert.Equal(noon.Date.AddHours(20), ReminderService.Times(noon, evening, wroteToday: false).First());
        Assert.Equal(noon.Date.AddDays(1).AddHours(20), ReminderService.Times(noon, evening, wroteToday: true).First());
        Assert.Equal(noon.Date.AddDays(1).AddHours(9), ReminderService.Times(noon, new TimeOnly(9, 0), wroteToday: false).First());
    }

    [Fact]
    public void Insights_need_enough_entries_and_a_clear_difference()
    {
        var analytics = new AnalyticsService();
        Assert.Empty(analytics.BuildInsights(On(1, 2, 3).ToList()));

        var entries = Enumerable.Range(0, 20)
            .Select(i => Entry(Today.AddDays(-i), mood: i % 2 == 0 ? "Happy" : "Sad", tags: i % 2 == 0 ? "Friends" : "Exams")).ToList();
        var insights = analytics.BuildInsights(entries);
        Assert.Contains(insights, i => i.Contains("Friends") && i.Contains("100%") && i.Contains("50%"));
        Assert.Contains(insights, i => i.StartsWith("None") && i.Contains("Exams"));

        Assert.Empty(analytics.BuildInsights(entries.Select(e => Entry(e.Date, tags: e.Tags)).ToList()));
    }

    [Fact]
    public void Lists_ignore_blanks_and_repeats() =>
        Assert.Equal(["Work", "Study"], TextList.Parse(" Work, ,Study,work,"));
}
