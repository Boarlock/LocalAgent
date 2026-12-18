using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity {

    private TaskCompletionSource<Uri?>? _uriTask;

    public async Task InitializeAsync() {

        foreach (var permission in ContentResolver!.PersistedUriPermissions) {

            await App.Perms.AddUri(permission.Uri);
        }
    }

    public async Task RequestPermissionAsync() {

        _uriTask = new TaskCompletionSource<Uri?>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var intent = new Intent(Intent.ActionOpenDocumentTree);

        intent.AddFlags(
            ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission |
            ActivityFlags.GrantPersistableUriPermission);

        StartActivityForResult(intent, 100);

        Uri? uri = await _uriTask.Task;

        if (uri is not null)
            await App.Perms.AddUri(uri);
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
