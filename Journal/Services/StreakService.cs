using Journal.Models;

namespace Journal.Services;

public sealed class StreakService
{
    public sealed record StreakSummary(
        int CurrentStreakDays,
        int LongestStreakDays,
        int MissedDaysLast30,
        IReadOnlyList<DateOnly> MissedDatesLast30);

    public StreakSummary Calculate(IEnumerable<JournalEntry> entries, DateOnly? today = null)
    {
        var todayValue = today ?? DateOnly.FromDateTime(DateTime.Today);

        var dateSet = new HashSet<DateOnly>(
            entries.Select(e => DateOnly.FromDateTime(e.EntryDate.Date)));

        var current = CalculateCurrentStreak(dateSet, todayValue);
        var longest = CalculateLongestStreak(dateSet);

        var missedDatesLast30 = new List<DateOnly>();
        for (var d = todayValue.AddDays(-29); d <= todayValue; d = d.AddDays(1))
        {
            if (!dateSet.Contains(d))
                missedDatesLast30.Add(d);
        }

        return new StreakSummary(
            CurrentStreakDays: current,
            LongestStreakDays: longest,
            MissedDaysLast30: missedDatesLast30.Count,
            MissedDatesLast30: missedDatesLast30);
    }

    private static int CalculateCurrentStreak(IReadOnlySet<DateOnly> dates, DateOnly today)
    {
        var streak = 0;
        var d = today;
        while (dates.Contains(d))
        {
            streak++;
            d = d.AddDays(-1);
        }

        return streak;
    }

    private static int CalculateLongestStreak(IReadOnlySet<DateOnly> dates)
    {
        if (dates.Count == 0)
            return 0;

        // O(n) longest consecutive run.
        var longest = 0;
        foreach (var d in dates)
        {
            // Only start counting at the beginning of a streak.
            if (dates.Contains(d.AddDays(-1)))
                continue;

            var len = 1;
            var next = d.AddDays(1);
            while (dates.Contains(next))
            {
                len++;
                next = next.AddDays(1);
            }

            if (len > longest)
                longest = len;
        }

        return longest;
    }
}