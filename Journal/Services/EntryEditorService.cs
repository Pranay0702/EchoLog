namespace Journal.Services;

/// <summary>Opens the entry dialog from any page and tells pages when entries change.</summary>
public sealed class EntryEditorService
{
    public event Action? Changed;
    public event Action? EntriesChanged;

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

    public void Close(string? message = null)
    {
        (IsOpen, Message) = (false, message);
        Changed?.Invoke();
        if (message is not null)
            EntriesChanged?.Invoke();
    }

    public void ClearMessage()
    {
        Message = null;
        Changed?.Invoke();
    }
}
