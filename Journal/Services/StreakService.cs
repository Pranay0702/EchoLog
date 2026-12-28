using Journal.Models;

namespace Journal.Services;

public sealed class StreakService
{
    public sealed record StreakSummary(int CurrentStreakDays, int LongestStreakDays, int MissedDaysLast30);

    public StreakSummary Calculate(IEnumerable<JournalEntry> entries, DateOnly? today = null)
    {
        var now = today ?? DateOnly.FromDateTime(DateTime.Today);
        var dates = entries.Select(e => e.Date).Where(d => d <= now).ToHashSet();

        if (dates.Count == 0)
            return new StreakSummary(0, 0, 0);

        // Today isn't over yet, so an unwritten today neither breaks a streak nor counts as missed.
        var current = 0;
        for (var d = dates.Contains(now) ? now : now.AddDays(-1); dates.Contains(d); d = d.AddDays(-1))
            current++;

        // Days before the first entry aren't missed days.
        var windowStart = now.AddDays(-29);
        var first = dates.Min();
        var missed = 0;
        for (var d = first > windowStart ? first : windowStart; d < now; d = d.AddDays(1))
        {
            if (!dates.Contains(d))
                missed++;
        }

        return new StreakSummary(current, LongestRun(dates), missed);
    }

    private static int LongestRun(HashSet<DateOnly> dates)
    {
        var longest = 0;
        foreach (var start in dates.Where(d => !dates.Contains(d.AddDays(-1))))
        {
            var length = 1;
            while (dates.Contains(start.AddDays(length)))
                length++;
            longest = Math.Max(longest, length);
        }

        return longest;
    }
}
