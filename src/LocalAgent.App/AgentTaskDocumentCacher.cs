using Android.Content;
using Android.Provider;
using LocalAgent.Core;

namespace LocalAgent.App;

public record AgentDocument(
    Guid Id,
    Uri Directory,
    Uri? Document,
    string Name,
    string Type,
    string Extension,
    string Path);

public sealed class AgentTaskDocumentCacher(AgentTask parent) {

    private readonly AgentTask Parent = parent;

    private static readonly string[] Projection = [

        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnMimeType];

    private const string Sep = "/";   // was "\\"; models expect '/'

    // OOM and cancellation abort the whole walk. They are never recorded as a
    // per-entry result and are never swallowed below this point.
    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
               or System.OperationCanceledException
               or Android.OS.OperationCanceledException;

    public void CacheEnumeratedDirectories() {

        Parent.RootDocuments.Clear();
        Parent.ChildrenDocuments.Clear();
        Parent.DocumentPaths.Clear();

        var context = Android.App.Application.Context;
        var resolver = context.ContentResolver ??
            throw new InvalidOperationException("ContentResolver unavailable.");

        Dictionary<string, int> namesSeen = [];

        foreach (Uri treeUri in App.PersistedUris) {

            string name = "Unknown Name";
            string? mime = null;
            string[] type_ext = ["Unknown Type", "Unknown Ext"];
            Uri? childUri = null;

            try {

                string treeDocId = DocumentsContract.GetTreeDocumentId(treeUri)!;
                childUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, treeDocId);

                if (childUri is not null) {

                    using var cursor = resolver.Query(childUri, Projection, null, null, null);

                    if (cursor is not null && cursor.MoveToFirst()) {

                        name = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[1])) ?? name;
                        mime = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[2]));

                        if (mime is not null && mime.Split('/') is { Length: 2 } split)
                            type_ext = split;
                    }
                }
            }
            catch (System.Exception) {

                childUri = null;
            }

            string newName = name;
            int count = 0;

            if (namesSeen.TryGetValue(name, out count)) {

                count++;
                newName = name + $"({count})";
            }

            namesSeen[name] = count;
            string path = newName + Sep;

            AgentDocument root = new(
                Guid.NewGuid(),
                treeUri,
                childUri,
                name,
                type_ext[0],
                type_ext[1],
                path);

            Parent.DocumentPaths[path] = root;
            Parent.RootDocuments.Add(root);
            
            if (mime is DocumentsContract.Document.MimeTypeDir)
                RecurseDirectories(
                    context,
                    resolver,
                    root,
                    path);
        }
    }

    private void RecurseDirectories(
        Context context,
        ContentResolver resolver,
        AgentDocument parent,
        string path) {

        if (parent.Document is null)
            return;

        List<AgentDocument> children = [];
        List<(AgentDocument Doc, string Path)> subDirectories = [];
        Dictionary<string, int> namesSeen = [];

        try {

            Uri treeUri = parent.Directory;
            string parentDocId = DocumentsContract.GetDocumentId(parent.Document)!;
            Uri? childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);

            if (childrenUri is not null) {

                using var cursor = resolver.Query(childrenUri, Projection, null, null, null);

                if (cursor is not null) {

                    int idCol = cursor.GetColumnIndexOrThrow(Projection[0]);
                    int nameCol = cursor.GetColumnIndexOrThrow(Projection[1]);
                    int mimeCol = cursor.GetColumnIndexOrThrow(Projection[2]);

                    while (cursor.MoveToNext()) {

                        string id = cursor.GetString(idCol) ?? string.Empty;
                        string name = cursor.GetString(nameCol) ?? "Unknown Name";
                        string? mime = cursor.GetString(mimeCol);
                        string[] type_ext = ["Unknown Type", "Unknown Ext"];

                        if (mime is not null && mime.Split('/') is { Length: 2 } split)
                            type_ext = split;

                        bool isDirectory = mime is DocumentsContract.Document.MimeTypeDir;
                        Uri? childUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, id);

                        string newName = name;
                        int count = 0;

                        if (namesSeen.TryGetValue(name, out count)) {

                            count++;
                            newName = name + $"({count})";
                        }

                        namesSeen[name] = count;

                        string childPath = path + newName + (isDirectory ? Sep : "");

                        AgentDocument child = new(
                            Guid.NewGuid(),
                            treeUri,
                            childUri,
                            name,
                            type_ext[0],
                            type_ext[1],
                            childPath);

                        Parent.DocumentPaths[childPath] = child;
                        children.Add(child);

                        if (isDirectory && childUri is not null)
                            subDirectories.Add((child, childPath));
                    }
                }
            }
        }
        catch (System.Exception ex) when (!IsAbort(ex)) {

            // This directory could not be listed; whatever was read before the failure is kept.
            System.Diagnostics.Debug.WriteLine($"Listing failed for {path}: {ex}");
        }
        finally {

            // Runs on success, handled errors, and while an abort unwinds, so a partial listing is kept.
            Parent.ChildrenDocuments[parent.Id] = children;
        }

        // Recurse only after the cursor is closed, so open cursors don't stack with depth.
        foreach (var (doc, docPath) in subDirectories)
            RecurseDirectories(context, resolver, doc, docPath);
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
