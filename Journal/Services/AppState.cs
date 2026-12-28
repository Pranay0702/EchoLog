using Journal.Models;

namespace Journal.Services;

public sealed class AppState
{
    public event Action? Changed;

    public string Theme { get; private set; } = "light";

    /// <summary>False until saved settings are loaded, so nothing shows before the lock is known.</summary>
    public bool IsInitialized { get; private set; }

    // Locking
    public bool LockEnabled { get; private set; }
    public bool HasPin { get; private set; }
    public bool IsUnlocked { get; private set; } = true;
    public bool CanLock => LockEnabled && HasPin;

    // UI preferences
    public int PageSize { get; private set; } = 10;

    public int WeeklyGoal { get; private set; } = DefaultWeeklyGoal;
    private const int DefaultWeeklyGoal = 5;

    public void Initialize(UserSettings settings, bool hasPin)
    {
        var (theme, pageSize, lockEnabled) = (settings.Theme, settings.PageSize, settings.LockEnabled);
        WeeklyGoal = settings.WeeklyGoal is >= 1 and <= 7 ? settings.WeeklyGoal : DefaultWeeklyGoal;
        Theme = string.IsNullOrWhiteSpace(theme) ? "light" : theme.Trim().ToLowerInvariant();
        PageSize = pageSize <= 0 ? 10 : pageSize;
        LockEnabled = lockEnabled;
        HasPin = hasPin;
        IsUnlocked = !(LockEnabled && HasPin);
        IsInitialized = true;
        Changed?.Invoke();
    }

    public void SetTheme(string theme)
    {
        Theme = string.IsNullOrWhiteSpace(theme) ? "light" : theme.Trim().ToLowerInvariant();
        Changed?.Invoke();
    }

    public void SetPageSize(int pageSize)
    {
        PageSize = pageSize <= 0 ? 10 : pageSize;
        Changed?.Invoke();
    }

    public void SetWeeklyGoal(int days)
    {
        WeeklyGoal = Math.Clamp(days, 1, 7);
        Changed?.Invoke();
    }

    public void SetLockState(bool enabled, bool hasPin)
    {
        LockEnabled = enabled;
        HasPin = hasPin;
        if (!(LockEnabled && HasPin))
            IsUnlocked = true;
        Changed?.Invoke();
    }

    public void Lock()
    {
        if (LockEnabled && HasPin)
        {
            IsUnlocked = false;
            Changed?.Invoke();
        }
    }

    public void Unlock()
    {
        IsUnlocked = true;
        Changed?.Invoke();
    }
}
