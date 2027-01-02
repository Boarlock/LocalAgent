using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace LocalAgent.App;

[Service(
    Name = "luna.AgentService",
    Exported = false,
    ForegroundServiceType = ForegroundService.TypeSpecialUse)]
public class AgentService : Service {

    public AgentService() {

        _app = (App)MauiControlsApp.Current!;
    }

    private readonly App _app;

    private const string Channel = "agent";
    private PowerManager.WakeLock? _wakeLock;

    public override IBinder? OnBind(Intent? intent)
        => null;

    public override StartCommandResult OnStartCommand(
        Intent? intent,
        StartCommandFlags flags,
        int startId) {

        var manager = (NotificationManager)GetSystemService(NotificationService)!;

        manager.CreateNotificationChannel(new NotificationChannel(
            Channel,
            "Agent tasks",
            NotificationImportance.Low));

        var notification = new Notification.Builder(this, Channel)
            .SetContentTitle("Luna is working")
            .SetSmallIcon(Android.Resource.Drawable.IcDialogInfo)
            .Build();

        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartForeground(1, notification, ForegroundService.TypeSpecialUse);
        else
            StartForeground(1, notification);

        var power = (PowerManager)GetSystemService(PowerService)!;

        _wakeLock = power.NewWakeLock(
            WakeLockFlags.Partial,
            "luna:task");

        _wakeLock!.Acquire(60 * 60 * 1000); // safety limit: 60 minutes

        _ = RunJobAsync(startId);
        return StartCommandResult.NotSticky;
    }

    // No need to wrap, Guards are handled at end points already
    private async Task RunJobAsync(int startId) {

        try {

            if (_app.Job is { } job)
                await job.RunAsync();
        }
        finally { StopSelf(startId); }
    }

    public override void OnDestroy() {

        _app.Job?.Cancel();

        if (_wakeLock?.IsHeld == true)
            _wakeLock.Release();

        _wakeLock?.Dispose();
        _wakeLock = null;

        base.OnDestroy();
    }
}
