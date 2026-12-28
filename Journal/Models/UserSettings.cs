using SQLite;

namespace Journal.Models;

public sealed class UserSettings
{
    // Single-row table (Id = 1)
    [PrimaryKey]
    public int Id { get; set; } = 1;

    // Theme: "light", "dark", "ocean", etc.
    public string Theme { get; set; } = "light";

    // Journal list preferences
    public int PageSize { get; set; } = 10;

    // Days per week the user wants to write. Rows saved by older versions read as 0.
    public int WeeklyGoal { get; set; } = 5;

    public string? DefaultMood { get; set; }

    // Daily reminder, in minutes after midnight
    public bool ReminderEnabled { get; set; }
    public int? ReminderMinutes { get; set; }

    // Security. AutoLockMinutes 0 means never.
    public int AutoLockMinutes { get; set; }
    public int FailedPinAttempts { get; set; }
    public DateTime? PinBlockedUntil { get; set; }
    public bool LockEnabled { get; set; } = false;
    public string? PinSaltBase64 { get; set; }
    public string? PinHashBase64 { get; set; }
    public int PinIterations { get; set; } = 120_000;
}