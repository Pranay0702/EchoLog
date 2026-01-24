namespace Journal.Services;

public sealed class AppState
{
    public event Action? Changed;

    public string Theme { get; private set; } = "light";

    // Locking
    public bool LockEnabled { get; private set; }
    public bool HasPin { get; private set; }
    public bool IsUnlocked { get; private set; } = true;

    // UI preferences
    public int PageSize { get; private set; } = 10;

    public void Initialize(string theme, int pageSize, bool lockEnabled, bool hasPin)
    {
        Theme = string.IsNullOrWhiteSpace(theme) ? "light" : theme.Trim().ToLowerInvariant();
        PageSize = pageSize <= 0 ? 10 : pageSize;
        LockEnabled = lockEnabled;
        HasPin = hasPin;
        IsUnlocked = !(LockEnabled && HasPin);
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
