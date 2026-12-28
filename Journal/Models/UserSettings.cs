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
    public string? PinSaltBase64 { get; set; }
    public int PinIterations { get; set; }
    public bool PinHasLetters { get; set; }

    // The journal's key, encrypted with the PIN and with the recovery code
    public string? PinKeyBase64 { get; set; }
    public string? RecoveryKeyBase64 { get; set; }

    // Versions before encryption stored a hash of the PIN, and could turn the lock off without removing it.
    public string? PinHashBase64 { get; set; }
    public bool LockEnabled { get; set; }

    [Ignore]
    public bool HasPin => PinSaltBase64 is not null && (PinKeyBase64 is not null || (PinHashBase64 is not null && LockEnabled));
}
