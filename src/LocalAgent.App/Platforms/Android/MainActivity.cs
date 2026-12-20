using Android.App;
using Android.Content;
using Android.Content.PM;
using System.Security;
using System.Diagnostics;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges =
        ConfigChanges.ScreenSize |
        ConfigChanges.Orientation |
        ConfigChanges.UiMode |
        ConfigChanges.ScreenLayout |
        ConfigChanges.SmallestScreenSize |
        ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity {

    private readonly SemaphoreSlim _uriLock = new(1, 1);
    private TaskCompletionSource<Uri?>? _uriTask;

    public void Update() {

        var uris = ContentResolver!.PersistedUriPermissions
            .Where(p => p?.Uri is not null)
            .Select(p => p.Uri!)
            .ToArray();

        App.Perms.AddUris(uris);
    }

    public async Task RequestPermissionAsync() {

        await _uriLock.WaitAsync();

        try {
            _uriTask = new TaskCompletionSource<Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);

            var intent = new Intent(Intent.ActionOpenDocumentTree);

            intent.AddFlags(
                ActivityFlags.GrantReadUriPermission |
                ActivityFlags.GrantWriteUriPermission |
                ActivityFlags.GrantPersistableUriPermission);

            StartActivityForResult(intent, 100);

            Uri? uri = await _uriTask.Task;

            if (uri is not null)
                App.Perms.AddUris(uri);
        }
        finally {

            _uriTask = null;
            _uriLock.Release();
        }
    }

    public void RevokePermissions(params Uri[] uris) {

        foreach (Uri uri in uris) {

            try {

                ContentResolver!.ReleasePersistableUriPermission(
                    uri,
                    ActivityFlags.GrantReadUriPermission |
                    ActivityFlags.GrantWriteUriPermission);
            }
            catch (SecurityException ex) {

                Debug.WriteLine("Permission has already been revoked: ", ex);
            }
        }

        App.Perms.RevokeUris(uris);
    }

    protected override void OnActivityResult(
        int requestCode,
        Result resultCode,
        Intent? data) {

        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode != 100)
            return;

        if (resultCode != Result.Ok ||
            data?.Data is not Uri uri) {

            _uriTask?.TrySetResult(null);
            return;
        }

        var flags = data.Flags &
            (ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission);

        ContentResolver!.TakePersistableUriPermission(uri, flags);

        _uriTask?.TrySetResult(uri);
    }
}
