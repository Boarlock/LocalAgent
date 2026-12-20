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

    public async Task RequestPermissionAsync() {

        await _uriLock.WaitAsync();

        try {

            var intent = new Intent(Intent.ActionOpenDocumentTree);

            intent.AddFlags(
                ActivityFlags.GrantReadUriPermission |
                ActivityFlags.GrantWriteUriPermission |
                ActivityFlags.GrantPersistableUriPermission);

            StartActivityForResult(intent, 100);
        }
        finally {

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

            return;
        }

        var flags = data.Flags &
            (ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission);

        ContentResolver!.TakePersistableUriPermission(uri, flags);
    }
}
