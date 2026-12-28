using Microsoft.Extensions.Logging;
using Journal.Data;
using Journal.Services;

namespace Journal;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.Services.AddMauiBlazorWebView();

        builder.Services.AddSingleton<AppDatabase>(sp =>
        {
            var path = Path.Combine(
                FileSystem.AppDataDirectory, "echolog.db");
            return new AppDatabase(path);
        });

        builder.Services.AddSingleton<SecurityService>();
        builder.Services.AddSingleton<BackupService>();
        builder.Services.AddSingleton<AnalyticsService>();
        builder.Services.AddSingleton<StreakService>();
        builder.Services.AddSingleton<PdfExportService>();
        builder.Services.AddSingleton<ReminderService>();
        builder.Services.AddSingleton<FileSaveService>();
        builder.Services.AddSingleton<AppState>();
        builder.Services.AddSingleton<EntryEditorService>();

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
