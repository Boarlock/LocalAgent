using Android.Content;
using Android.Provider;
using Android.Webkit;

namespace LocalAgent.App;

public static class AgentTaskDocumentCacher {

    private static readonly string[] Projection =
        [
        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnMimeType,
        DocumentsContract.Document.ColumnSize,
        ];

    private const string Sep = "/";

    public static void CacheEnumeratedDirectories(
        AgentDocumentIndex documents,
        bool clearRestoredEntries) {

        documents.Clear(clearRestoredEntries);

        var context = Android.App.Application.Context;
        var resolver = context.ContentResolver
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        Dictionary<string, int> rootNamesSeen = [];

        foreach (Uri treeUri in StorageAccess.PersistedUris) {

            int rootId = documents.NextId();
            documents.TreeUrisByRootId[rootId] = treeUri;

            string name = "Unknown Root";
            string? mime = null;
            Uri? rootDocUri = null;

            // The root's OWN row (not its children): name and mime type.
            // Cancel / out-of-memory are rethrown so the whole walk stops.

            OperationResult result = Guard.Run( () => {

                string treeDocId = DocumentsContract.GetTreeDocumentId(treeUri)!;
                Uri? docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, treeDocId);

                if (docUri is null)
                    return OperationResult.InvalidURI;

                rootDocUri = docUri;

                using var cursor = resolver.Query(docUri, Projection, null, null, null);

                if (cursor is null)
                    return OperationResult.ProviderUnavailable;

                if (!cursor.MoveToFirst())
                    return OperationResult.NotFound;

                name = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[1])) ?? name;
                mime = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[2]));

                return OperationResult.Ok;
            }, rethrowAbort: true);

            bool resultOk = result is OperationResult.Ok;
            bool isDirectory = resultOk && mime is DocumentsContract.Document.MimeTypeDir;

            string rootType = "directory";
            string rootExt = string.Empty;

            if (resultOk)
                (rootType, rootExt) = ResolveTypeAndExtension(name, mime, isDirectory);

            string rootPath = DeduplicateName(name, rootNamesSeen) + Sep;

            AgentDocument root = new(
                Id: rootId,
                RootId: rootId,
                ParentDocument: null,
                Document: rootDocUri,
                Name: name,
                Type: rootType,
                Extension: rootExt,
                Size: 0,
                Path: rootPath,
                Result: result);

            documents.RootIds.Add(rootId);
            documents.DocumentById[rootId] = root;
            documents.IdByPath[rootPath] = rootId;

            if (isDirectory)
                RecurseDirectories(documents, resolver, root);
        }
    }

    private static void RecurseDirectories(
        AgentDocumentIndex documents,
        ContentResolver resolver,
        AgentDocument parent) {

        if (parent.Document is null)
            return;

        if (!documents.TreeUrisByRootId.TryGetValue(parent.RootId, out Uri? treeUri))
            return;

        List<int> childIds = [];
        List<AgentDocument> subDirectories = [];
        Dictionary<string, int> namesSeen = [];
        OperationResult listResult = OperationResult.GeneralFailure;

        try {

            listResult = Guard.Run(() => {

                string parentDocId = DocumentsContract.GetDocumentId(parent.Document)!;
                Uri? childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocId);

                if (childrenUri is null)
                    return OperationResult.InvalidURI;

                using var cursor = resolver.Query(childrenUri, Projection, null, null, null);

                if (cursor is null)
                    return OperationResult.ProviderUnavailable;

                int idCol = cursor.GetColumnIndexOrThrow(Projection[0]);
                int nameCol = cursor.GetColumnIndexOrThrow(Projection[1]);
                int mimeCol = cursor.GetColumnIndexOrThrow(Projection[2]);
                int sizeCol = cursor.GetColumnIndexOrThrow(Projection[3]);

                while (cursor.MoveToNext()) {

                    string id = cursor.GetString(idCol) ?? string.Empty;
                    string name = cursor.GetString(nameCol) ?? "Unknown Name";
                    string? mime = cursor.GetString(mimeCol);
                    long size = 0;

                    bool isDirectory = mime is DocumentsContract.Document.MimeTypeDir;
                    var (docType, ext) = ResolveTypeAndExtension(name, mime, isDirectory);

                    if (!isDirectory)
                        size = Math.Max(0, cursor.GetLong(sizeCol));

                    Uri? childDocUri = string.IsNullOrEmpty(id)
                        ? null
                        : DocumentsContract.BuildDocumentUriUsingTree(treeUri, id);

                    string uniqueName = DeduplicateName(name, namesSeen);
                    string childPath = parent.Path + uniqueName + (isDirectory ? Sep : string.Empty);

                    int childId = documents.NextId();
                    AgentDocument child = new(
                        Id: childId,
                        RootId: parent.RootId,
                        ParentDocument: parent.Document,
                        Document: childDocUri,
                        Name: name,
                        Type: docType,
                        Size: size,
                        Extension: ext,
                        Path: childPath,
                        Result: OperationResult.Ok);

                    documents.DocumentById[childId] = child;
                    documents.IdByPath[childPath] = childId;
                    childIds.Add(childId);

                    if (isDirectory)
                        subDirectories.Add(child);
                }

                return OperationResult.Ok;
            }, rethrowAbort: true);
        }
        catch (System.Exception ex) when (ExceptionExtensions.IsAbort(ex)) {

            // Marker (below) says Cancelled / OutOfMemory, then the abort keeps unwinding.
            listResult = ex.GetOperationResult();
            throw;
        }
        finally {

            // Runs on success, handled errors, and while an abort unwinds, so a partial listing is kept.
            // The marker is deliberately NOT registered in IdByPath since it is not a real child.
            if (listResult is not OperationResult.Ok) {

                int markerId = documents.NextId();
                AgentDocument marker = new(
                    Id: markerId,
                    RootId: parent.RootId,
                    ParentDocument: parent.Document,
                    Document: null,
                    Name: "(listing incomplete)",
                    Type: "error",
                    Size: 0,
                    Extension: string.Empty,
                    Path: parent.Path,
                    Result: listResult);

                documents.DocumentById[markerId] = marker;
                childIds.Add(markerId);
            }

            documents.ChildrenByParentId[parent.Id] = childIds;
        }

        // Recurse only after the cursor is closed, so open cursors don't stack with depth.
        foreach (AgentDocument doc in subDirectories)
            RecurseDirectories(documents, resolver, doc);
    }

    private static string DeduplicateName(
        string name,
        Dictionary<string, int> seen) {

        if (!seen.TryGetValue(name, out int count)) {

            seen[name] = 0;
            return name;
        }

        string candidate;

        do {

            count++;
            candidate = $"{name}({count})";

        } while (seen.ContainsKey(candidate));

        seen[name] = count;
        seen[candidate] = 0;
        return candidate;
    }

    private static (string Type, string Extension) ResolveTypeAndExtension(
        string displayName,
        string? mime,
        bool isDirectory) {

        if (isDirectory)
            return ("directory", string.Empty);

        // 1. Prefer the actual extension on COLUMN_DISPLAY_NAME when present.
        string extFromName = ExtractExtension(displayName);

        // 2. Fallback to Android's MIME -> extension map (and overrides for gaps).
        string? extFromMime = null;

        if (!string.IsNullOrWhiteSpace(mime)) {

            extFromMime = MimeOverrides.TryGetValue(mime, out string? mapped)
                ? mapped
                : MimeTypeMap.Singleton?.GetExtensionFromMimeType(mime.Trim().ToLowerInvariant());
        }

        string extension = !string.IsNullOrEmpty(extFromName)
            ? extFromName
            : NormalizeExtension(extFromMime);

        // 3. Keep Type as the high-level MIME category (or "file" if missing).
        string type = "file";

        if (!string.IsNullOrWhiteSpace(mime)) {

            int slash = mime.IndexOf('/');
            type = slash > 0 ? mime[..slash].Trim().ToLowerInvariant() : mime.Trim().ToLowerInvariant();
        }

        return (type, extension);
    }

    private static string ExtractExtension(string name) {

        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        string trimmed = name.Trim();

        // Optional: handle common compound archives before Path.GetExtension.
        if (trimmed.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase))
            return "tar.gz";

        if (trimmed.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase))
            return "tar.bz2";

        return NormalizeExtension(System.IO.Path.GetExtension(trimmed));
    }

    private static string NormalizeExtension(string? ext)
        => string.IsNullOrWhiteSpace(ext)
            ? string.Empty
            : ext.Trim().TrimStart('.').ToLowerInvariant();

    private static readonly Dictionary<string, string> MimeOverrides = new(StringComparer.OrdinalIgnoreCase) {

        ["text/markdown"] = "md",
        ["text/x-markdown"] = "md",
        ["application/json"] = "json",
        ["application/yaml"] = "yaml",
        ["application/x-yaml"] = "yml",
        ["application/toml"] = "toml"
    };
}
