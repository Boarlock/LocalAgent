using Android.Content;
using Android.Provider;
using AndroidX.DocumentFile.Provider;
using Java.Lang;
using LocalAgent.Core;
using Uri = Android.Net.Uri;

namespace LocalAgent.App;

public record struct Document(DocumentFile Doc, DirectoryStatus IsDirectory);

public class ModelTools(TaskState parent) {

    private readonly TaskState Parent = parent;

    public void CacheEnumeratedDirectories() {

        Parent.Documents.Clear();

        var context = Android.App.Application.Context;

        foreach (Uri dir in App.PersistedUris) {

            DocumentFile? directory = DocumentFile.FromTreeUri(
                context,
                dir);

            if (directory is null)
                continue;

            RecurseDirectories(directory);
        }
    }

    private void RecurseDirectories(DocumentFile parent) {

        var context = Android.App.Application.Context;
        Dictionary<Document, ToolResult> docs = [];

        try {

            foreach (DocumentFile child in parent.ListFiles()) {

                var result = GetDirectoryStatus(
                        context.ContentResolver!,
                        child.Uri!);

                if (result.IsDirectory is bool isDirectory) {

                    if (isDirectory) {

                        docs.Add(new Document(child, DirectoryStatus.True), result.Result);
                        RecurseDirectories(child);
                    }
                    else {

                        docs.Add(new Document(child, DirectoryStatus.False), result.Result);
                    }
                }
                else {

                    docs.Add(new Document(child, DirectoryStatus.Unknown), result.Result);
                }
            }
        }
        catch (System.Exception ex) {

            docs[new Document(parent, DirectoryStatus.True)] = GetToolResult(ex);
        }

        Parent.Documents[parent] = docs;
    }

    private static ToolResult GetToolResult(System.Exception ex) {

        return ex switch {

            System.Security.SecurityException =>
                ToolResult.PermissionDenied,

            SecurityException =>
                ToolResult.PermissionDenied,

            IllegalArgumentException =>
                ToolResult.InvalidURI,

            OperationCanceledException =>
                ToolResult.Cancelled,

            Android.Database.SQLException =>
                ToolResult.DatabaseFailure,

            Android.OS.RemoteException =>
                ToolResult.RemoteFailure,

            OutOfMemoryException =>
                ToolResult.OutOfMemory,

            _ => ToolResult.GeneralFailure
        };
    }

    public static (bool? IsDirectory, ToolResult Result) GetDirectoryStatus(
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

            cursor?.Dispose();
        }
    }
}
