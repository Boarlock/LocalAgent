using Android.App;
using Android.Content;
using Android.Content.PM;
using System.Security;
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

    public void RequestPermission() {

        var intent = new Intent(Intent.ActionOpenDocumentTree);

        intent.AddFlags(
            ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission |
            ActivityFlags.GrantPersistableUriPermission |
            ActivityFlags.GrantPrefixUriPermission);

        StartActivityForResult(intent, 1001);
    }

    public void RevokePermissions(params Uri[] uris) {

        foreach (Uri uri in uris) {

            try {

                ContentResolver!.ReleasePersistableUriPermission(
                    uri,
                    ActivityFlags.GrantReadUriPermission |
                    ActivityFlags.GrantWriteUriPermission |
                    ActivityFlags.GrantPrefixUriPermission);
            }
            catch (System.Exception ex) {

                Debug.WriteLine($"Permission has already been revoked: {ex.Message}");
            }
        }
    }

    protected override void OnActivityResult(
        int requestCode,
        Result resultCode,
        Intent? data) {

        base.OnActivityResult(requestCode, resultCode, data);

        if (requestCode != 1001)
            return;

        if (resultCode != Result.Ok ||
            data?.Data is not Uri uri) 
            return;
        
        var flags = data.Flags &
            (ActivityFlags.GrantReadUriPermission |
            ActivityFlags.GrantWriteUriPermission);

        ContentResolver!.TakePersistableUriPermission(uri, flags);
    }
}
