using Android.Content;
using Android.Provider;
using AndroidX.DocumentFile.Provider;
using LocalAgent.Core;
using static Android.Provider.ContactsContract;
using static Java.Util.Jar.Attributes;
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

        Parent.RootResults.Clear();
        Parent.Documents.Clear();
        Parent.DocumentPaths.Clear();

        var context = Android.App.Application.Context;
        Dictionary<string, int> nameCounts = [];

        foreach (Uri dir in App.PersistedUris) {

            string name = dir.GetFileName(context) ?? "Unknown";
            nameCounts.TryGetValue(name, out int count);
            count++;

            nameCounts[name] = count;

            if (count > 1)
                name = $"{name} ({count})";

            string path = name + "\\";
            DocumentFile? directory = null;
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
                Document doc1 = new(name, directory, DirectoryStatus.True, result);
                Parent.RootResults.Add(doc1);
                Parent.DocumentPaths.Add(path, doc1);

                if (result is ToolResult.OutOfMemory or ToolResult.Cancelled)
                    throw;

                continue;
            }

            Document doc2 = new(name, directory, DirectoryStatus.True, result);
            Parent.RootResults.Add(doc2);
            Parent.DocumentPaths.Add(path, doc2);

            if (result is ToolResult.Ok)
                RecurseDirectories(directory!, path);
        }
    }

    private void RecurseDirectories(
        DocumentFile parent,
        string path) {

        var context = Android.App.Application.Context;
        List<Document> docs = [];
        string newPath = path;

        try {

            foreach (DocumentFile child in parent.ListFiles()) {

                string name = child.Uri?.GetFileName(context) ?? "Unknown";

                var result = GetDirectoryStatus(
                        context.ContentResolver!,
                        child.Uri!);

                if (result.IsDirectory is bool isDirectory) {

                    if (isDirectory) {

                        newPath = path + name + "\\";
                        Document doc1 = new(name, child, DirectoryStatus.True, result.Result);
                        docs.Add(doc1);
                        Parent.DocumentPaths.Add(newPath, doc1);
                        RecurseDirectories(child, newPath);
                    }
                    else {

                        newPath = path + name;
                        Document doc2 = new(name, child, DirectoryStatus.False, result.Result);
                        docs.Add(doc2);
                        Parent.DocumentPaths.Add(newPath, doc2);
                    }
                }
                else {

                    newPath = path + name;
                    Document doc3 = new(name, child, DirectoryStatus.Unknown, result.Result);
                    docs.Add(doc3);
                    Parent.DocumentPaths.Add(newPath, doc3);
                }
            }
        }
        catch (System.Exception ex) {

            ToolResult result = GetToolResult(ex);
            newPath = path + (parent.Name ?? "Unknown") + "\\";
            Document doc4 = new(parent.Name ?? "Unknown", parent, DirectoryStatus.True, result);
            docs.Add(doc4);
            Parent.DocumentPaths.Add(newPath, doc4);

            if (result is ToolResult.OutOfMemory or ToolResult.Cancelled)
                throw;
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

            ToolResult result = GetToolResult(ex);

            if (result is ToolResult.OutOfMemory or ToolResult.Cancelled)
                throw;

            return (null, result);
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
