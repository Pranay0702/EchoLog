using Android.App;
using Android.Content;
using Android.Content.PM;

namespace Journal;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private const int CreateDocumentRequest = 4201;
    private static TaskCompletionSource<Android.Net.Uri?>? _document;

    /// <summary>Opens Android's save window. Returns null when the user cancels.</summary>
    public static Task<Android.Net.Uri?> CreateDocumentAsync(string fileName)
    {
        _document?.TrySetResult(null);
        _document = new();
        var intent = new Intent(Intent.ActionCreateDocument)
            .AddCategory(Intent.CategoryOpenable)!
            .SetType(fileName.EndsWith(".pdf") ? "application/pdf" : "application/json")!
            .PutExtra(Intent.ExtraTitle, fileName)!;
        Platform.CurrentActivity!.StartActivityForResult(intent, CreateDocumentRequest);
        return _document.Task;
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == CreateDocumentRequest)
            _document?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
    }
}
