
namespace LocalAgent.App;

public static class StorageAccess {

    public static Uri[] PersistedUris
        => [ .. AndroidApp.Context.ContentResolver!
               .PersistedUriPermissions
               .Where(p => p?.Uri is not null)
               .Select(p => p.Uri!) ];
}
