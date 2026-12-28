using Journal.Models;

namespace Journal.Tests;

public class EntryRulesTests : TestJournal
{
    [Theory]
    [InlineData(0, 12, true)]   // today
    [InlineData(-1, 12, false)] // yesterday
    [InlineData(-1, 2, true)]   // yesterday, before 3 am
    [InlineData(-1, 3, false)]  // yesterday, at 3 am
    [InlineData(-2, 2, false)]
    [InlineData(1, 12, false)]  // tomorrow
    public void Only_today_can_be_written(int daysFromToday, int hour, bool expected)
    {
        var now = Today.ToDateTime(new TimeOnly(hour, 0));
        Assert.Equal(expected, EntryRules.CanWrite(Today.AddDays(daysFromToday), now));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task The_database_refuses_locked_days(int daysFromToday)
    {
        await Assert.ThrowsAsync<EntryRuleException>(() => Db.SaveEntryAsync(Entry(Today.AddDays(daysFromToday))));
        Assert.Empty(await Db.GetEntriesAsync());
    }

    [Fact]
    public async Task An_entry_locks_when_its_day_is_over()
    {
        var saved = await Db.SaveEntryAsync(Entry(Today, "First version"));
        Clock.Now = Clock.Now.AddDays(1);
        saved.Content = "Changed later";
        await Assert.ThrowsAsync<EntryRuleException>(() => Db.SaveEntryAsync(saved));
        Assert.Equal("First version", (await Db.GetEntryByDateAsync(Today))!.Content);
    }

    [Fact]
    public async Task Locked_entries_can_be_marked_and_deleted()
    {
        var saved = await Db.SaveEntryAsync(Entry(Today));
        Clock.Now = Clock.Now.AddDays(5);
        await Db.SetFavoriteAsync(saved, true);
        Assert.True((await Db.GetEntryByDateAsync(Today))!.IsFavorite);
        await Db.DeleteEntryAsync(saved);
        Assert.Empty(await Db.GetEntriesAsync());
    }

    [Fact]
    public async Task There_is_one_entry_per_day()
    {
        await Db.SaveEntryAsync(Entry(Today, "One"));
        await Db.SaveEntryAsync(Entry(Today, "Two"));
        Assert.Equal("Two", Assert.Single(await Db.GetEntriesAsync()).Content);
    }

    [Fact]
    public void Problems_are_found()
    {
        Assert.Null(EntryRules.Problem(Entry(Today)));
        Assert.NotNull(EntryRules.Problem(Entry(Today, "  ")));
        Assert.NotNull(EntryRules.Problem(Entry(Today, mood: "Unknown")));
        Assert.NotNull(EntryRules.Problem(Entry(Today, tags: string.Join(",", Enumerable.Range(1, EntryRules.MaxTags + 1)))));
        Assert.NotNull(EntryRules.Problem(Entry(Today, new string('a', EntryRules.MaxContentLength + 1))));
        var longTitle = Entry(Today);
        longTitle.Title = new string('a', EntryRules.MaxTitleLength + 1);
        Assert.NotNull(EntryRules.Problem(longTitle));
    }

    [Fact]
    public async Task Photos_follow_the_entry()
    {
        var saved = await Db.SaveEntryAsync(Entry(Today));
        for (var i = 0; i < EntryRules.MaxPhotos; i++)
            await Db.AddPhotoAsync(Today, [1, 2]);
        await Assert.ThrowsAsync<EntryRuleException>(() => Db.AddPhotoAsync(Today, [1]));

        Clock.Now = Clock.Now.AddDays(1);
        await Assert.ThrowsAsync<EntryRuleException>(async () => await Db.DeletePhotoAsync((await Db.GetPhotosAsync(Today))[0]));
        await Db.DeleteEntryAsync(saved);
        Assert.Empty(await Db.GetPhotosAsync(Today));
    }
}
