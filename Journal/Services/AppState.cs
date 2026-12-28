using Journal.Models;

namespace Journal.Services;

/// <summary>The settings pages need while the app is open, and whether it's locked.</summary>
public sealed class AppState
{
    public static readonly TimeOnly DefaultReminderTime = new(20, 0);
    private const int DefaultWeeklyGoal = 5;
    private const int DefaultPageSize = 10;

    public event Action? Changed;

    /// <summary>False until saved settings are loaded, so nothing shows before the lock is known.</summary>
    public bool IsInitialized { get; private set; }

    public string Theme { get; private set; } = "light";
    public int PageSize { get; private set; } = DefaultPageSize;
    public int WeeklyGoal { get; private set; } = DefaultWeeklyGoal;
    public string DefaultMood { get; private set; } = Mood.Default;
    public bool ReminderEnabled { get; private set; }
    public TimeOnly ReminderTime { get; private set; } = DefaultReminderTime;

    public bool HasPin { get; private set; }
    public bool LockEnabled { get; private set; }
    public int AutoLockMinutes { get; private set; }
    public bool IsUnlocked { get; private set; } = true;
    public bool CanLock => LockEnabled && HasPin;

    /// <summary>Takes over the saved settings. The first call also decides whether the app starts locked.</summary>
    public void Apply(UserSettings s)
    {
        Theme = string.IsNullOrWhiteSpace(s.Theme) ? "light" : s.Theme.Trim().ToLowerInvariant();
        PageSize = s.PageSize > 0 ? s.PageSize : DefaultPageSize;
        WeeklyGoal = s.WeeklyGoal is >= 1 and <= 7 ? s.WeeklyGoal : DefaultWeeklyGoal;
        DefaultMood = s.DefaultMood is { } mood && Mood.All.Contains(mood) ? mood : Mood.Default;
        ReminderEnabled = s.ReminderEnabled;
        ReminderTime = s.ReminderMinutes is { } minutes and >= 0 and < 24 * 60
            ? TimeOnly.MinValue.AddMinutes(minutes) : DefaultReminderTime;
        HasPin = !string.IsNullOrWhiteSpace(s.PinHashBase64) && !string.IsNullOrWhiteSpace(s.PinSaltBase64);
        LockEnabled = s.LockEnabled;
        AutoLockMinutes = Math.Max(0, s.AutoLockMinutes);

        if (!IsInitialized || !CanLock)
            IsUnlocked = !CanLock;
        IsInitialized = true;
        Changed?.Invoke();
    }

    public void Lock()
    {
        if (!CanLock || !IsUnlocked)
            return;
        IsUnlocked = false;
        Changed?.Invoke();
    }

    public void Unlock()
    {
        IsUnlocked = true;
        Changed?.Invoke();
    }
}
