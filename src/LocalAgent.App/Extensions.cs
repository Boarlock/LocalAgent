using Android.Content;
using Android.Provider;
using LocalAgent.StateMachine;

namespace LocalAgent.App;

public static class UriExtensions {

    public static string? GetFileName(this Uri uri, Context context) {

        try {

            // 1. Handle content:// URIs (Storage Access Framework, FileProvider, MediaStore)
            if (uri.Scheme == ContentResolver.SchemeContent) {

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

            // 2. Fallback for file:// URIs or if the query returns null
            return !string.IsNullOrEmpty(uri.Path)
                ? Path.GetFileName(uri.Path)
                : null;
        }
        catch (System.Exception) {

            // Unable to retrieve filename.
        }

        return null;
    }
}

public static class StateMachineExtensions {

    public static (State?, SubState?) GetActiveStates(this Machine machine) {

        State? state;
        SubState? sub;

        state = machine.CurrentState;
        sub = state?.CurrentState;

        return (state, sub);
    }
}
