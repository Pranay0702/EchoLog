#if IOS || MACCATALYST
using Foundation;
using UserNotifications;
#elif ANDROID
using Android.App;
using Android.Content;
#endif

namespace Journal.Services;

/// <summary>
/// Daily reminders as system notifications, so they arrive when the app is closed.
/// A day that's already written gets none.
/// </summary>
public sealed class ReminderService
{
    // On Apple devices each day is its own notification, and 64 can be pending. They're topped up every time the app opens.
    public const int DaysAhead = 30;

    private const string Title = "Time to write";
    private const string Body = "Take a minute to note down your day.";

#if IOS || MACCATALYST
    public static bool IsSupported => true;

    /// <summary>Asks once. Later calls return what the user chose.</summary>
    public async Task<bool> RequestPermissionAsync()
    {
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(
            UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
        return granted;
    }

    public async Task ScheduleAsync(bool enabled, TimeOnly time, bool wroteToday)
    {
        var center = UNUserNotificationCenter.Current;
        center.RemoveAllPendingNotificationRequests();
        if (!enabled)
            return;

        foreach (var at in Times(DateTime.Now, time, wroteToday))
        {
            var content = new UNMutableNotificationContent
            {
                Title = Title,
                Body = Body,
                Sound = UNNotificationSound.Default
            };
            var when = new NSDateComponents { Year = at.Year, Month = at.Month, Day = at.Day, Hour = at.Hour, Minute = at.Minute };
            var trigger = UNCalendarNotificationTrigger.CreateTrigger(when, repeats: false);
            await center.AddNotificationRequestAsync(UNNotificationRequest.FromIdentifier($"reminder-{at:yyyyMMdd}", content, trigger));
        }
    }
#elif ANDROID
    public static bool IsSupported => true;

    private const string MinutesKey = "reminder-minutes";
    private const string WrittenKey = "reminder-written";
    private const string Channel = "reminders";

    public async Task<bool> RequestPermissionAsync() =>
        await Permissions.RequestAsync<Permissions.PostNotifications>() == PermissionStatus.Granted;

    public Task ScheduleAsync(bool enabled, TimeOnly time, bool wroteToday)
    {
        // Kept outside the journal, because the alarm also has to work while it's locked.
        Preferences.Set(MinutesKey, enabled ? time.Hour * 60 + time.Minute : -1);
        Preferences.Set(WrittenKey, wroteToday ? DateTime.Today : DateTime.MinValue);
        SetNextAlarm();
        return Task.CompletedTask;
    }

    // Only the next reminder is an alarm. It sets the one after it, so they never run out.
    private static void SetNextAlarm()
    {
        var context = Android.App.Application.Context;
        var alarms = (AlarmManager)context.GetSystemService(Context.AlarmService)!;
        var alarm = PendingIntent.GetBroadcast(context, 0, new Intent(context, typeof(ReminderReceiver)),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        alarms.Cancel(alarm);

        var minutes = Preferences.Get(MinutesKey, -1);
        if (minutes < 0)
            return;
        var at = Times(DateTime.Now, TimeOnly.MinValue.AddMinutes(minutes), Preferences.Get(WrittenKey, DateTime.MinValue) == DateTime.Today).First();
        alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, new DateTimeOffset(at).ToUnixTimeMilliseconds(), alarm);
    }

    private static void Notify(Context context)
    {
        var manager = (NotificationManager)context.GetSystemService(Context.NotificationService)!;
        Notification.Builder builder;
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            manager.CreateNotificationChannel(new NotificationChannel(Channel, "Daily reminder", NotificationImportance.Default));
            builder = new Notification.Builder(context, Channel);
        }
        else
        {
#pragma warning disable CA1422 // The only way before Android 8.
            builder = new Notification.Builder(context);
#pragma warning restore CA1422
        }

        var open = PendingIntent.GetActivity(context, 0, context.PackageManager!.GetLaunchIntentForPackage(context.PackageName!), PendingIntentFlags.Immutable);
        manager.Notify(1, builder.SetContentTitle(Title)!.SetContentText(Body)!
            .SetSmallIcon(Android.Resource.Drawable.IcPopupReminder)!.SetContentIntent(open)!.SetAutoCancel(true)!.Build());
    }

    /// <summary>Runs when an alarm goes off, and after a restart, which clears alarms.</summary>
    [BroadcastReceiver(Enabled = true, Exported = false)]
    [IntentFilter([Intent.ActionBootCompleted])]
    public sealed class ReminderReceiver : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            if (context is not null && intent?.Action != Intent.ActionBootCompleted)
                ReminderService.Notify(context);
            SetNextAlarm();
        }
    }
#else
    public static bool IsSupported => false;
    public Task<bool> RequestPermissionAsync() => Task.FromResult(false);
    public Task ScheduleAsync(bool enabled, TimeOnly time, bool wroteToday) => Task.CompletedTask;
#endif

    /// <summary>When to remind: every day at the time, skipping today if it's written or the time has passed.</summary>
    public static IEnumerable<DateTime> Times(DateTime now, TimeOnly time, bool wroteToday) =>
        Enumerable.Range(0, DaysAhead).Select(i => now.Date.AddDays(i) + time.ToTimeSpan())
            .Where(at => at > now && !(wroteToday && at.Date == now.Date));
}
