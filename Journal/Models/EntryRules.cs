namespace Journal.Models;

/// <summary>The rules every entry follows. The database checks them too, not only the pages.</summary>
public static class EntryRules
{
    /// <summary>Yesterday stays open until this hour, so writing past midnight isn't cut off.</summary>
    public const int DayClosesAtHour = 3;

    public const int MaxTitleLength = 120;
    public const int MaxContentLength = 50_000;
    public const int MaxTags = 10;
    public const int MaxTagLength = 30;
    public const int MaxCategoryLength = 40;
    public const int MaxSecondaryMoods = 2;
    public const int MaxPhotos = 4;

    /// <summary>Only today's entry can be written or changed.</summary>
    public static bool CanWrite(DateOnly date, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        return date == today || (date == today.AddDays(-1) && now.Hour < DayClosesAtHour);
    }

    /// <summary>Why a day can't be written, or null when it can.</summary>
    public static string? WhyLocked(DateOnly date, DateTime now) =>
        CanWrite(date, now) ? null
        : date > DateOnly.FromDateTime(now) ? "This day hasn't happened yet. You can write it when it comes."
        : "Past days are locked, so your journal stays as you wrote it.";

    /// <summary>What's wrong with an entry's content, or null when it's fine.</summary>
    public static string? Problem(JournalEntry entry)
    {
        var tags = TextList.Parse(entry.Tags);
        return string.IsNullOrWhiteSpace(entry.Content) ? "Write something to save this entry."
            : entry.Content.Length > MaxContentLength ? $"Entries can have up to {MaxContentLength:N0} characters."
            : (entry.Title ?? "").Trim().Length > MaxTitleLength ? $"Titles can have up to {MaxTitleLength} characters."
            : (entry.Category ?? "").Trim().Length > MaxCategoryLength ? $"Categories can have up to {MaxCategoryLength} characters."
            : tags.Count > MaxTags ? $"Entries can have up to {MaxTags} tags."
            : tags.Any(t => t.Length > MaxTagLength) ? $"Tags can have up to {MaxTagLength} characters."
            : !Mood.All.Contains(entry.PrimaryMood) ? "Choose a mood."
            : TextList.Parse(entry.SecondaryMoods).Count > MaxSecondaryMoods ? $"Choose up to {MaxSecondaryMoods} other moods."
            : null;
    }
}

/// <summary>Thrown when a change would break <see cref="EntryRules"/>. The message is safe to show.</summary>
public sealed class EntryRuleException(string message) : Exception(message);
