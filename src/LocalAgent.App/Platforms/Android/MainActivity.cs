using Android.App;
using Android.Content;
using Android.Content.PM;
using System.Diagnostics;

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

    private readonly SemaphoreSlim _lock = new(1, 1);
    private TaskCompletionSource<bool>? _source;
    private const int PermissionRequestCode = 1001;

    // Don't need to wrap any of these methods in Guards, low chance of throwing
    public async Task<bool> RequestPermissionAsync() {

        if (!_lock.Wait(0))
            return false;

        _source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var intent = new Intent(Intent.ActionOpenDocumentTree);

        intent.AddFlags(
            ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission |
            ActivityFlags.GrantPersistableUriPermission |
            ActivityFlags.GrantPrefixUriPermission);

        try { StartActivityForResult(intent, PermissionRequestCode); }
        catch (System.Exception) {

            _source = null;
            _lock.Release();
            return false;
        }

        return await _source.Task;
    }

    public bool RevokePermissions(params Uri[] uris) {

        if (!_lock.Wait(0))
            return false;

        try {

            foreach (Uri uri in uris) {

                ContentResolver!.ReleasePersistableUriPermission(
                    uri,
                    ActivityFlags.GrantReadUriPermission |
                    ActivityFlags.GrantWriteUriPermission |
                    ActivityFlags.GrantPrefixUriPermission);
            }
        }
        catch (System.Exception) { return false; }
        finally { _lock.Release(); }
        return true; // Only reports revocations were processed successfully
    }

    protected override void OnActivityResult(
        int requestCode,
        Result resultCode,
        Intent? data) {

        base.OnActivityResult(requestCode, resultCode, data);

        if (_source is null ||
            requestCode != PermissionRequestCode)
            return;

        try {

            if (resultCode != Result.Ok ||
                data?.Data is not Uri uri) {

                _source.TrySetResult(false);
                return;
            }

            var flags = data.Flags &
                (ActivityFlags.GrantReadUriPermission |
                ActivityFlags.GrantWriteUriPermission);

            ContentResolver!.TakePersistableUriPermission(uri, flags);
            _source.TrySetResult(true);
        }
        finally {

            _source = null;
            _lock.Release();
        }
    }
}
