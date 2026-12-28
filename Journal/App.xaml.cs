namespace Journal;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new MainPage()) { Title = "EchoLog", MinimumWidth = 420, MinimumHeight = 560 };
        // The app can close at any point after this, so save what's being written.
        window.Deactivated += async (_, _) =>
        {
            if (IPlatformApplication.Current?.Services.GetService<Journal.Services.EntryEditorService>() is { } editor)
                await editor.SaveNowAsync();
        };
#if MACCATALYST
        // The sidebar runs to the top of the window, so the title bar only shows the window buttons.
        window.HandlerChanged += (_, _) =>
        {
            if ((window.Handler?.PlatformView as UIKit.UIWindow)?.WindowScene?.Titlebar is { } titlebar)
            {
                titlebar.TitleVisibility = UIKit.UITitlebarTitleVisibility.Hidden;
                titlebar.Toolbar = null;
            }
        };
#elif WINDOWS
        (window.Width, window.Height) = (1280, 840);
#endif
        return window;
    }
}
