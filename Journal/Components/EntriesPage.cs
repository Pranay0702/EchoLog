using Journal.Data;
using Journal.Models;
using Journal.Services;
using Microsoft.AspNetCore.Components;

namespace Journal.Components;

/// <summary>Base for pages that list entries. Reloads them whenever the entry dialog saves or deletes.</summary>
public abstract class EntriesPage : ComponentBase, IDisposable
{
    [Inject] protected AppDatabase Database { get; set; } = default!;
    [Inject] protected EntryEditorService Editor { get; set; } = default!;

    /// <summary>All entries, newest first. Null until the first load finishes.</summary>
    protected List<JournalEntry>? Entries { get; private set; }

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    protected override async Task OnInitializedAsync()
    {
        Editor.EntriesChanged += Reload;
        await LoadAsync();
    }

    protected virtual void OnEntriesLoaded() { }
    protected virtual Task OnEntriesLoadedAsync() => Task.CompletedTask;

    protected static bool CanWrite(DateOnly date) => EntryRules.CanWrite(date, DateTime.Now);

    private async Task LoadAsync()
    {
        Entries = await Database.GetEntriesAsync();
        OnEntriesLoaded();
        await OnEntriesLoadedAsync();
    }

    private void Reload() => InvokeAsync(async () =>
    {
        await LoadAsync();
        StateHasChanged();
    });

    public void Dispose()
    {
        Editor.EntriesChanged -= Reload;
        GC.SuppressFinalize(this);
    }
}
