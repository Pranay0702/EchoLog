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

    private const int MinEntriesForInsights = 10;
    private const int MinEntriesPerGroup = 3;

    /// <summary>
    /// Plain sentences about which tags and weekdays go with good days.
    /// Empty until there are enough entries for a comparison to mean something.
    /// </summary>
    public IReadOnlyList<string> BuildInsights(IReadOnlyList<JournalEntry> entries)
    {
        if (entries.Count < MinEntriesForInsights)
            return [];

        static bool IsPositive(JournalEntry e) => Mood.Tone(e.PrimaryMood) == "positive";
        static double Share(IReadOnlyCollection<JournalEntry> group) => group.Count(IsPositive) * 100.0 / group.Count;

        var overall = Share(entries.ToList());
        var insights = new List<string>();

        var tags = entries.SelectMany(e => TextList.Parse(e.Tags).Select(t => (Tag: t, Entry: e)))
            .GroupBy(x => x.Tag, x => x.Entry, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() >= MinEntriesPerGroup)
            .Select(g => (g.Key, Share: Share(g.ToList())))
            .OrderByDescending(x => x.Share).ToList();

        // Smaller differences than this are more likely chance than a pattern.
        const int clearDifference = 15;
        if (tags.Count > 0 && tags[0].Share - overall >= clearDifference)
            insights.Add($"{tags[0].Share:N0}% of entries tagged {tags[0].Key} have a positive mood, compared with {overall:N0}% overall.");
        if (tags.Count > 1 && overall - tags[^1].Share >= clearDifference)
            insights.Add($"{(tags[^1].Share < 0.5 ? "None" : $"Only {tags[^1].Share:N0}%")} of your entries tagged {tags[^1].Key} have a positive mood.");

        var days = entries.GroupBy(e => e.Date.DayOfWeek)
            .Where(g => g.Count() >= MinEntriesPerGroup)
            .Select(g => (g.Key, Share: Share(g.ToList())))
            .OrderByDescending(x => x.Share).ToList();
        if (days.Count > 1 && days[0].Share - overall >= clearDifference)
            insights.Add($"{days[0].Key}s are your best days: {days[0].Share:N0}% have a positive mood.");

        return insights;
    }
}
