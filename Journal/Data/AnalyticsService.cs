using Journal.Models;

namespace Journal.Data;

public sealed class AnalyticsService
{
    public sealed record CountItem(string Key, int Count);
    public sealed record WordCountPoint(DateOnly Date, int Words);

    public sealed record AnalyticsSnapshot(
        IReadOnlyList<CountItem> MoodCounts,
        IReadOnlyList<CountItem> TagCounts,
        IReadOnlyList<WordCountPoint> WordCountTrend);

    public AnalyticsSnapshot BuildSnapshot(IEnumerable<JournalEntry> entries, int trendDays = 30)
    {
        var entryList = entries.ToList();

        var moodCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var tagCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var e in entryList)
        {
            foreach (var mood in TextList.Parse($"{e.PrimaryMood},{e.SecondaryMoods}"))
            {
                if (!moodCounts.TryAdd(mood, 1))
                    moodCounts[mood]++;
            }

            foreach (var tag in TextList.Parse(e.Tags))
            {
                if (!tagCounts.TryAdd(tag, 1))
                    tagCounts[tag]++;
            }
        }

        var moodList = moodCounts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Select(kv => new CountItem(kv.Key, kv.Value))
            .ToList();

        var tagList = tagCounts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key)
            .Select(kv => new CountItem(kv.Key, kv.Value))
            .ToList();

        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = today.AddDays(-(trendDays - 1));

        var wordCountByDate = entryList
            .GroupBy(e => DateOnly.FromDateTime(e.EntryDate.Date))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.WordCount));

        var trend = new List<WordCountPoint>(capacity: trendDays);
        for (var d = from; d <= today; d = d.AddDays(1))
        {
            trend.Add(new WordCountPoint(d, wordCountByDate.TryGetValue(d, out var w) ? w : 0));
        }

        return new AnalyticsSnapshot(
            MoodCounts: moodList,
            TagCounts: tagList,
            WordCountTrend: trend);
    }
}
