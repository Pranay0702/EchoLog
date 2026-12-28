namespace Journal.Services;

/// <summary>Opens the entry dialog from any page and tells pages when entries change.</summary>
public sealed class EntryEditorService
{
    public event Action? Changed;
    public event Action? EntriesChanged;

    /// <summary>Raised when the app may be about to close, so the open draft can be saved.</summary>
    public event Func<Task>? SaveRequested;

    public bool IsOpen { get; private set; }
    public DateOnly Date { get; private set; }
    public string? PresetMood { get; private set; }

    /// <summary>Confirmation shown briefly after a save or delete.</summary>
    public string? Message { get; private set; }

    public void Open(DateOnly date, string? presetMood = null)
    {
        (IsOpen, Date, PresetMood, Message) = (true, date, presetMood, null);
        Changed?.Invoke();
    }

    /// <summary>Closes the dialog. A message means entries changed.</summary>
    public void Close(string? message = null)
    {
        (IsOpen, Message) = (false, message);
        Changed?.Invoke();
        if (message is not null)
            NotifyEntriesChanged();
    }

    public void NotifyEntriesChanged() => EntriesChanged?.Invoke();

    public Task SaveNowAsync() => SaveRequested?.Invoke() ?? Task.CompletedTask;

    public void ClearMessage()
    {
        Message = null;
        Changed?.Invoke();
    }
}
