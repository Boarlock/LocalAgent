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

public class ModelTools(TaskState parent) {

    private readonly TaskState Parent = parent;

    public void CacheEnumeratedDirectories() {

        Parent.CachedDocs = false;
        Parent.RootResults.Clear();
        Parent.Documents.Clear();

        var context = Android.App.Application.Context;
        Dictionary<string, int> nameCounts = [];

        foreach (Uri dir in App.PersistedUris) {

            string name = dir.GetFileName(context) ?? "Unknown";
            nameCounts.TryGetValue(name, out int count);
            count++;

            nameCounts[name] = count;

            if (count > 1)
                name = $"{name} ({count})";

            DocumentFile? directory;
            ToolResult result;

            try {

                directory = DocumentFile.FromTreeUri(
                    context,
                    dir);

                result = directory is null
                    ? ToolResult.InvalidURI
                    : ToolResult.Ok;
            }
            catch (System.Exception ex) {

                result = GetToolResult(ex);
                continue;
            }

            Parent.RootResults.Add(new Document(name, directory, DirectoryStatus.True, result));

            if (result is ToolResult.Ok)
                RecurseDirectories(directory!);
        }

        Parent.CachedDocs = true;
    }

    private void RecurseDirectories(DocumentFile parent) {

        var context = Android.App.Application.Context;
        List<Document> docs = [];

        try {

            foreach (DocumentFile child in parent.ListFiles()) {

                string name = child.Uri?.GetFileName(context) ?? "Unknown";

                var result = GetDirectoryStatus(
                        context.ContentResolver!,
                        child.Uri!);

                if (result.IsDirectory is bool isDirectory) {

                    if (isDirectory) {

                        docs.Add(new Document(name, child, DirectoryStatus.True, result.Result));
                        RecurseDirectories(child);
                    }
                    else {

                        docs.Add(new Document(name, child, DirectoryStatus.False, result.Result));
                    }
                }
                else {

                    docs.Add(new Document(name, child, DirectoryStatus.Unknown, result.Result));
                }
            }
        }
        catch (System.Exception ex) {

            docs.Add(new Document("Unknown", parent, DirectoryStatus.True, GetToolResult(ex)));
        }

        Parent.Documents[parent] = docs;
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
        catch (System.Exception ex) {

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
