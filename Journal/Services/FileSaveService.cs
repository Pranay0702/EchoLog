#if IOS || MACCATALYST
using Foundation;
using UIKit;
#endif

namespace Journal.Services;

/// <summary>Lets the user choose where a file goes: a save window on Apple and Android devices, the share sheet on Windows.</summary>
public sealed class FileSaveService
{
    /// <summary>Returns false when the user cancels.</summary>
    public async Task<bool> SaveAsync(string fileName, Func<Stream, Task> write)
    {
#if ANDROID
        // Written straight to the chosen place, so no readable copy stays in the app.
        if (await MainActivity.CreateDocumentAsync(fileName) is not { } uri)
            return false;
        await using var output = Android.App.Application.Context.ContentResolver!.OpenOutputStream(uri)
            ?? throw new IOException("The file couldn't be opened.");
        await write(output);
        return true;
#else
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
        await Share.Default.RequestAsync(new ShareFileRequest(fileName, new ShareFile(path)));
        return true;
#endif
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
