using LocalAgent.Core;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public struct DirResult(Uri dir, ToolResult result) {

    public Guid Id = new();
    public Uri Dir = dir;
    public ToolResult Result = result;
}

public class Tools {

    public IEnumerable<DirResult> GetDirectories<T>(
        Func<T, bool> pred,
        CancellationToken cancel) {

        List<DirResult> dirs = [];

        for (int i = 0; i < App.Perms.Uris.Count; i++) {

            Uri uri = App.Perms.Uris[i];
            dirs.Add(new DirResult(uri, ToolResult.None));

            if (cancel.IsCancellationRequested)
                dirs[i].Result = ToolResult.Cancelled;

            if (pred(T)) 
                dirs[i].Result = ToolResult.Skipped;


        }
    } 
}
