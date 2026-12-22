using Android.Content;
using Android.Provider;
using LocalAgent.Core;
using Android.Webkit;

namespace LocalAgent.App;

public record AgentDocument(
    int Id,
    int RootId,
    Uri? ParentDocument, // null for roots; parent's Document URI for children
    Uri? Document,       // this item's own document URI (null if unresolved)
    string Name,
    string Type,
    string Extension,
    string Path,
    CacheResult Result);

public sealed class AgentDocumentIndex {

    public List<int> RootIds { get; } = [];
    public Dictionary<int, AgentDocument> DocumentById { get; } = [];
    public Dictionary<int, List<int>> ChildrenByParentId { get; } = [];
    public Dictionary<string, int> IdByPath { get; } = [];
    public Dictionary<int, Uri> TreeUrisByRootId { get; } = [];

    public void Clear() {

        RootIds.Clear();
        DocumentById.Clear();
        ChildrenByParentId.Clear();
        IdByPath.Clear();
        TreeUrisByRootId.Clear();
    }

    public IEnumerable<AgentDocument> Roots => RootIds.Select(id => DocumentById[id]);

    public bool TryGetByPath(
        string path,
        out AgentDocument? doc) {

        string bare = path.TrimEnd('/');

        if ((IdByPath.TryGetValue(path, out int id) ||
            IdByPath.TryGetValue(bare, out id) ||
            IdByPath.TryGetValue(bare + "/", out id)) &&
            DocumentById.TryGetValue(id, out var found)) {

            doc = found;
            return true;
        }

        doc = null;
        return false;
    }
}

public sealed class AgentTaskDocumentCacher(AgentTask parent) {

    private readonly AgentTask Parent = parent;

    private static readonly string[] Projection =
        [
        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnMimeType
        ];

    private const string Sep = "/";

    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
               or System.OperationCanceledException
               or Android.OS.OperationCanceledException;

    public void CacheEnumeratedDirectories() {

        int integerId = 0;
        var index = Parent.Documents;
        index.Clear();

        var context = Android.App.Application.Context;
        var resolver = context.ContentResolver ??
            throw new InvalidOperationException("ContentResolver unavailable.");

        Dictionary<string, int> rootNamesSeen = [];

        foreach (Uri treeUri in App.PersistedUris) {

            integerId++;
            index.TreeUrisByRootId[integerId] = treeUri;

            string name = "Unknown Root";
            string? mime = null;
            string rootType = "directory";
            string rootExt = string.Empty;
            CacheResult result = CacheResult.InvalidURI;
            Uri? rootDocUri = null;

            try {

                string treeDocId = DocumentsContract.GetTreeDocumentId(treeUri)!;
                rootDocUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, treeDocId);

                if (rootDocUri is not null) {

                    using var cursor = resolver.Query(rootDocUri, Projection, null, null, null);

                    if (cursor is not null && cursor.MoveToFirst()) {

                        name = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[1])) ?? name;
                        mime = cursor.GetString(cursor.GetColumnIndexOrThrow(Projection[2]));

                        bool isDirectory = mime is DocumentsContract.Document.MimeTypeDir;
                        (rootType, rootExt) = ResolveTypeAndExtension(name, mime, isDirectory);
                        result = CacheResult.Ok;
                    }
                }
            }
            catch (System.Exception ex) when (!IsAbort(ex)) {

                result = GetCacheResult(ex);
            }

            string uniqueName = DeduplicateName(name, rootNamesSeen);
            string rootPath = uniqueName + Sep;

            AgentDocument root = new(
                Id: integerId,
                RootId: integerId,
                ParentDocument: null,
                Document: rootDocUri,
                Name: name,
                Type: rootType,
                Extension: rootExt,
                Path: rootPath,
                Result: result);

            index.RootIds.Add(integerId);
            index.DocumentById[integerId] = root;
            index.IdByPath[rootPath] = integerId;

            if (result is CacheResult.Ok && mime is DocumentsContract.Document.MimeTypeDir)
                RecurseDirectories(index, resolver, root, rootPath, ref integerId);
        }
    }

    private static void RecurseDirectories(
        AgentDocumentIndex index,
        ContentResolver resolver,
        AgentDocument parent,
        string parentPath,
        ref int integerId) {

        if (parent.Document is null)
            return;

        if (!index.TreeUrisByRootId.TryGetValue(parent.RootId, out Uri? treeUri))
            return;

        List<int> childIds = [];
        List<(AgentDocument Doc, string Path)> subDirectories = [];
        Dictionary<string, int> namesSeen = [];
        CacheResult listResult = CacheResult.InvalidURI;

        try {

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

                        bool isDirectory = mime is DocumentsContract.Document.MimeTypeDir;
                        var (docType, ext) = ResolveTypeAndExtension(name, mime, isDirectory);

                        Uri? childDocUri = string.IsNullOrEmpty(id)
                            ? null
                            : DocumentsContract.BuildDocumentUriUsingTree(treeUri, id);

                        CacheResult childResult = childDocUri is null ? CacheResult.InvalidURI : CacheResult.Ok;

                        string uniqueName = DeduplicateName(name, namesSeen);
                        string childPath = parentPath + uniqueName + (isDirectory ? Sep : string.Empty);

                        integerId++;
                        AgentDocument child = new(
                            Id: integerId,
                            RootId: parent.RootId,
                            ParentDocument: parent.Document,
                            Document: childDocUri,
                            Name: name,
                            Type: docType,
                            Extension: ext,
                            Path: childPath,
                            Result: childResult);

                        index.DocumentById[integerId] = child;
                        index.IdByPath[childPath] = integerId;
                        childIds.Add(integerId);

                        if (isDirectory && childResult is CacheResult.Ok)
                            subDirectories.Add((child, childPath));
                    }

                    listResult = CacheResult.Ok;
                }
            }
        }
        catch (System.Exception ex) when (IsAbort(ex)) {

            listResult = GetCacheResult(ex);   // marker says Cancelled / OutOfMemory
            throw;
        }
        catch (System.Exception ex) when (!IsAbort(ex)) {

            // This directory could not be listed (fully); whatever was read before the failure is kept.
            listResult = GetCacheResult(ex);
            System.Diagnostics.Debug.WriteLine($"Listing failed for {parentPath}: {ex}");
        }
        finally {

            // Runs on success, handled errors, and while an abort unwinds, so a partial listing is kept.
            if (listResult is not CacheResult.Ok) {

                integerId++;
                AgentDocument marker = new(
                    Id: integerId,
                    RootId: parent.RootId,
                    ParentDocument: parent.Document,
                    Document: null,
                    Name: "(listing incomplete)",
                    Type: "error",
                    Extension: string.Empty,
                    Path: parentPath,
                    Result: listResult);

                index.DocumentById[integerId] = marker;
                childIds.Add(integerId);
            }

            index.ChildrenByParentId[parent.Id] = childIds;
        }

        // Recurse only after the cursor is closed, so open cursors don't stack with depth.
        foreach (var (doc, docPath) in subDirectories)
            RecurseDirectories(index, resolver, doc, docPath, ref integerId);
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

    private static CacheResult GetCacheResult(System.Exception ex) {

        return ex switch {

            System.Security.SecurityException =>
                CacheResult.PermissionDenied,

            Java.Lang.SecurityException =>
                CacheResult.PermissionDenied,

            Java.Lang.IllegalArgumentException =>
                CacheResult.InvalidURI,

            System.OperationCanceledException =>
                CacheResult.Cancelled,

            Android.OS.OperationCanceledException =>
                CacheResult.Cancelled,

            Android.Database.SQLException =>
                CacheResult.DatabaseFailure,

            Android.OS.RemoteException =>
                CacheResult.RemoteFailure,

            System.OutOfMemoryException =>
                CacheResult.OutOfMemory,

            _ => CacheResult.GeneralFailure
        };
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

    private static readonly Dictionary<string, string> MimeOverrides = new(StringComparer.OrdinalIgnoreCase) {

        ["text/markdown"] = "md",
        ["text/x-markdown"] = "md",
        ["application/json"] = "json",
        ["application/yaml"] = "yaml",
        ["application/x-yaml"] = "yml",
        ["application/toml"] = "toml"
    };

    private static string NormalizeExtension(string? ext)
        => string.IsNullOrWhiteSpace(ext) ? string.Empty : ext.Trim().TrimStart('.').ToLowerInvariant();
}
