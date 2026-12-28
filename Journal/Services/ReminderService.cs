#if IOS || MACCATALYST
using Foundation;
using UserNotifications;
#endif

namespace Journal.Services;

/// <summary>
/// Daily reminders as system notifications, so they arrive when the app is closed.
/// Each day is its own notification: a day that's already written gets none.
/// </summary>
public sealed class ReminderService
{
    // Apple allows 64 pending notifications. They're topped up every time the app opens.
    public const int DaysAhead = 30;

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
                Title = "Time to write",
                Body = "Take a minute to note down your day.",
                Sound = UNNotificationSound.Default
            };
            var when = new NSDateComponents { Year = at.Year, Month = at.Month, Day = at.Day, Hour = at.Hour, Minute = at.Minute };
            var trigger = UNCalendarNotificationTrigger.CreateTrigger(when, repeats: false);
            await center.AddNotificationRequestAsync(UNNotificationRequest.FromIdentifier($"reminder-{at:yyyyMMdd}", content, trigger));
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
