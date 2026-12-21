using Android.Content;
using Android.Provider;
using AndroidX.DocumentFile.Provider;
using LocalAgent.Core;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public record Document(
    string Name,
    DocumentFile? Directory,
    DirectoryStatus IsDirectory,
    ToolResult Result);

public sealed class TaskDocumentCacher(Task parent) {

    private readonly Task Parent = parent;
    private const string Sep = "/";   // was "\\"; models expect '/'

    // OOM and cancellation abort the whole walk. They are never recorded as a
    // per-entry result and are never swallowed below this point.
    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
               or System.OperationCanceledException
               or Android.OS.OperationCanceledException;

    // "name", then "name (2)", "name (3)"...
    private static string Unique(
        Dictionary<string, int> seen,
        string name) {

        seen.TryGetValue(name, out int n);
        seen[name] = ++n;
        return n == 1 ? name : $"{name} ({n})";
    }

    public void CacheEnumeratedDirectories() {

        Parent.RootResults.Clear();
        Parent.Documents.Clear();
        Parent.DocumentPaths.Clear();

        var context = Android.App.Application.Context;
        Dictionary<string, int> rootNames = [];

        foreach (Uri dir in App.PersistedUris) {

            string name = Unique(rootNames, dir.GetFileName(context) ?? "Unknown");
            string path = name + Sep;

            DocumentFile? directory = null;
            ToolResult result = ToolResult.Ok;

            try {

                directory = DocumentFile.FromTreeUri(context, dir);

                if (directory is null)
                    result = ToolResult.InvalidURI;
            }
            catch (System.Exception ex) {

                result = GetToolResult(ex);
            }

            Document root = new(name, directory, DirectoryStatus.True, result);
            Parent.RootResults.Add(root);
            Parent.DocumentPaths[path] = root;

            if (result is ToolResult.Ok)
                RecurseDirectories(directory!, path);
        }
    }

    private void RecurseDirectories(
        DocumentFile parent,
        string path) {

        var context = Android.App.Application.Context;
        List<Document> docs = [];
        Dictionary<string, int> seen = [];   // names within THIS directory

        try {

            foreach (DocumentFile child in parent.ListFiles()) {

                string name = Unique(seen, child.Uri?.GetFileName(context) ?? "Unknown");

                var (isDir, result) = GetDirectoryStatus(context.ContentResolver!, child.Uri!);

                DirectoryStatus status = isDir switch {
                    true => DirectoryStatus.True,
                    false => DirectoryStatus.False,
                    null => DirectoryStatus.Unknown
                };

                string childPath = path + name + (isDir == true ? Sep : "");
                Document doc = new(name, child, status, result);

                docs.Add(doc);
                Parent.DocumentPaths[childPath] = doc;   // indexer: never throws on a duplicate

                if (isDir == true)
                    RecurseDirectories(child, childPath);
            }
        }
        catch (System.Exception ex) when (!IsAbort(ex)) {

            // ListFiles (or something unexpected) failed for THIS directory. Record that
            // inside it without registering a path, since this entry is not a real child.
            docs.Add(new Document("(listing incomplete)", null, DirectoryStatus.Unknown, GetToolResult(ex)));
        }
        finally {

            // Runs on success, on handled errors, and while an abort unwinds,
            // so the partial listing is always kept.
            Parent.Documents[parent] = docs;
        }
    }

    private static ToolResult GetToolResult(System.Exception ex) {

        return ex switch {

            System.Security.SecurityException =>
                ToolResult.PermissionDenied,

            Java.Lang.SecurityException =>
                ToolResult.PermissionDenied,

            Java.Lang.IllegalArgumentException =>
                ToolResult.InvalidURI,

            System.OperationCanceledException =>
                ToolResult.Cancelled,

            Android.OS.OperationCanceledException =>
                ToolResult.Cancelled,

            Android.Database.SQLException =>
                ToolResult.DatabaseFailure,

            Android.OS.RemoteException =>
                ToolResult.RemoteFailure,

            System.OutOfMemoryException =>
                ToolResult.OutOfMemory,

            _ => ToolResult.GeneralFailure
        };
    }

    private static (bool? IsDirectory, ToolResult Result) GetDirectoryStatus(
        ContentResolver resolver,
        Uri uri) {

        Android.Database.ICursor? cursor = null;

        try {

            cursor = resolver.Query(
                uri,
                [DocumentsContract.Document.ColumnMimeType],
                null,
                null,
                null);

            if (cursor is null || !cursor.MoveToFirst() || cursor.IsNull(0))
                return (null, ToolResult.InvalidURI);

            string? mimeType = cursor.GetString(0);

            if (mimeType == DocumentsContract.Document.MimeTypeDir)
                return (true, ToolResult.Ok);

            return (false, ToolResult.Ok);
        }
        catch (System.Exception ex) when (!IsAbort(ex)) {

            return (null, GetToolResult(ex));
        }
        finally {

            try {

                cursor?.Dispose();
            }
            catch (System.Exception) {

                // Ignore cleanup failure.
            }
        }
    }
}
