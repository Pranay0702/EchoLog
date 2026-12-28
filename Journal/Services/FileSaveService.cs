#if IOS || MACCATALYST
using Foundation;
using UIKit;
#endif

namespace Journal.Services;

/// <summary>Lets the user choose where a file goes: a save window on Apple devices, the share sheet elsewhere.</summary>
public sealed class FileSaveService
{
    /// <summary>Returns false when the user cancels.</summary>
    public async Task<bool> SaveAsync(string fileName, Func<Stream, Task> write)
    {
        var path = Path.Combine(FileSystem.CacheDirectory, fileName);
        await using (var file = File.Create(path))
            await write(file);

#if IOS || MACCATALYST
        try
        {
            return await MainThread.InvokeOnMainThreadAsync(() => PickDestinationAsync(path));
        }
        finally
        {
            File.Delete(path);
        }
#else
        await Share.Default.RequestAsync(new ShareFileRequest("EchoLog backup", new ShareFile(path)));
        return true;
#endif
    }

#if IOS || MACCATALYST
    private static Task<bool> PickDestinationAsync(string path)
    {
        var done = new TaskCompletionSource<bool>();
        var picker = new UIDocumentPickerViewController([NSUrl.FromFilename(path)], asCopy: true);
        picker.DidPickDocumentAtUrls += (_, _) => done.TrySetResult(true);
        picker.WasCancelled += (_, _) => done.TrySetResult(false);

        var page = Platform.GetCurrentUIViewController()
            ?? throw new InvalidOperationException("There's no window to show the save window in.");
        page.PresentViewController(picker, true, null);
        return done.Task;
    }
#endif
}
