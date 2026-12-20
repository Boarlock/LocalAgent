using Android.Content;
using Android.Provider;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public static class UriExtensions {
    public static string? GetFileName(this Uri uri, Context context) {

        try {

            using var cursor = context.ContentResolver?.Query(
                uri,
                [IOpenableColumns.DisplayName],
                null,
                null,
                null);

            if (cursor != null && cursor.MoveToFirst()) {

                int index = cursor.GetColumnIndex(IOpenableColumns.DisplayName);

                if (index != -1 && !cursor.IsNull(index))
                    return cursor.GetString(index);
            }
        }
        catch (System.Exception) {

            // Unable to retrieve filename.
        }

        return null;
    }
}
