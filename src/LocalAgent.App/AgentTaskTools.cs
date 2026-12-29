using Android.Content;
using Android.Provider;
using MarkItDown.CSharp;
using System.Text.Json;
using Application = Android.App.Application;

namespace LocalAgent.App;

public static class AgentTaskTools {

    private static readonly App _app;

    static AgentTaskTools() {

        _app = (App)Microsoft.Maui.Controls.Application.Current!;
    }

    private static readonly JsonSerializerOptions WriteOptions = new() {

        WriteIndented = true
    };

    private static readonly string[] Projection =
        [
        DocumentsContract.Document.ColumnDocumentId,
        DocumentsContract.Document.ColumnDisplayName
        ];

    public static async Task<OperationOutcome<string?>> ReadFile(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc ||
            check.Result is OperationResult.NotAFile)
            return new(check.Result, null);

        var result = await Guard<string?>.RunAsync(async () => {

            token.ThrowIfCancellationRequested();

            ContentResolver resolver = Application.Context.ContentResolver!
                ?? throw new InvalidOperationException("ContentResolver unavailable.");

            // Guard handles the exception
            using Stream stream = resolver.OpenInputStream(doc.Document!)
                ?? throw new Java.Lang.IllegalStateException("Input stream is null");

            using var converter = new Converter();

            token.ThrowIfCancellationRequested();

            var result = await converter.ConvertStreamAsync(
                stream,
                new StreamInfo {

                    FileName = doc.Name,
                    Extension = doc.Extension
                });

            return result.TextContent;
        });

        // If conversion fails
        if (result.Result is not OperationResult.Ok)
            return result;

        // If text is empty or null conversion failed or empty file
        if (string.IsNullOrEmpty(result.Value))
            return result with { Result = OperationResult.UnsupportedFormat };

        var writeResult = await WriteReadFile(doc, result.Value!);

        if (writeResult is not OperationResult.Ok)
            writeResult = OperationResult.PartialSuccess;

        return result with {

            Result = writeResult
        };
    }

    public static async Task<OperationResult> RenameDocument(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        string newName,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (documents.RootIds.Contains(doc.Id))
            return OperationResult.CannotModifyRoot;

        bool isDirectory = doc.Type is AgentDocumentIndex.DirectoryType;

        // Keep the file's extension, including its casing
        if (!isDirectory && doc.Extension.Length > 0 &&
            doc.Name.EndsWith("." + doc.Extension, StringComparison.OrdinalIgnoreCase)) {

            string suffix = doc.Name[^(doc.Extension.Length + 1)..];

            if (!newName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                newName += suffix;
        }

        if (newName == doc.Name)
            return OperationResult.AlreadyExists;

        if (!TextValidator.IsValidDocumentName(newName))
            return OperationResult.InvalidName;

        string oldPath = doc.Path.TrimEnd('/');
        string newPath = oldPath[..(oldPath.LastIndexOf('/') + 1)] + newName + (isDirectory ? "/" : string.Empty);

        // TryGetByPath catches both a file and a folder with that name
        if (documents.TryGetByPath(newPath, out _))
            return OperationResult.AlreadyExists;

        var result = await RenameCore(documents, doc, newPath, newName, token);

        if (result is not OperationResult.Ok || !isDirectory)
            return result;

        return UpdateChildren(documents, documents.DocumentById[doc.Id]);
    }

    private static async Task<OperationResult> RenameCore(
        AgentDocumentIndex<Uri> documents,
        AgentDocument doc,
        string newPath,
        string newName,
        CancellationToken token) {

        if (documents.IdByPath.ContainsKey(newPath))
            return OperationResult.AlreadyExists;

        return await Guard.RunAsync(async () => {

            RestoreEntry entry = new(RestoreType.Rename, doc.Path, newPath);

            var save = await AddRestoreEntryAsync(documents, entry);

            if (save is not OperationResult.Ok)
                return save;

            token.ThrowIfCancellationRequested();

            ContentResolver resolver = Application.Context.ContentResolver!
                ?? throw new InvalidOperationException("ContentResolver unavailable.");

            // If this throws, the outcome is unknown, so the entry stays.
            var renamedUri = DocumentsContract.RenameDocument(
                resolver,
                doc.Document!,
                newName);

            if (renamedUri is null) {

                await RemoveRestoreEntryAsync(documents, entry);
                return OperationResult.IoError;
            }

            documents.IdByPath.Remove(doc.Path);
            documents.IdByPath[newPath] = doc.Id;

            documents.DocumentById[doc.Id] = doc with {

                Name = newName,
                Path = newPath,
                Document = renamedUri
            };

            return OperationResult.Ok;
        });
    }

    // The rename already happened, so no cancellation check here
    private static OperationResult UpdateChildren(
        AgentDocumentIndex<Uri> documents,
        AgentDocument parent) {

        if (!documents.ChildrenByParentId.TryGetValue(parent.Id, out var childIds) ||
            childIds.Count == 0)
            return OperationResult.Ok;

        Uri treeUri = documents.TreeUrisByRootId[parent.RootId];
        Dictionary<string, string> docIdByName = [];

        var result = Guard.Run(() => {

            string dirDocId = DocumentsContract.GetDocumentId(parent.Document)!;
            Uri childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, dirDocId)!;

            using var cursor = Application.Context.ContentResolver!.Query(childrenUri, Projection, null, null, null);

            if (cursor is null)
                return OperationResult.ProviderUnavailable;

            int idCol = cursor.GetColumnIndexOrThrow(Projection[0]);
            int nameCol = cursor.GetColumnIndexOrThrow(Projection[1]);

            while (cursor.MoveToNext())
                docIdByName[cursor.GetString(nameCol)!] = cursor.GetString(idCol)!;

            return OperationResult.Ok;
        });

        if (result is not OperationResult.Ok)
            return OperationResult.PartialSuccess;

        result = OperationResult.Ok;

        foreach (int childId in childIds) {

            var child = documents.DocumentById[childId];

            // "(listing incomplete)" marker: shares the parent's path, not in IdByPath
            if (child.Type is "error") {

                documents.DocumentById[childId] = child with {

                    ParentDocument = parent.Document,
                    Path = parent.Path };

                continue;
            }

            bool childIsDir = child.Type is AgentDocumentIndex.DirectoryType;

            string childName = child.Path.TrimEnd('/');
            childName = childName[(childName.LastIndexOf('/') + 1)..];

            string childPath = parent.Path + childName + (childIsDir ? "/" : "");

            Uri? uri = docIdByName.TryGetValue(child.Name, out var docId)
                ? DocumentsContract.BuildDocumentUriUsingTree(treeUri, docId)
                : null;

            var updated = child with {

                ParentDocument = parent.Document,
                Document = uri,
                Path = childPath,
                Result = uri is null ? OperationResult.NotFound : child.Result
            };

            documents.IdByPath.Remove(child.Path);
            documents.IdByPath[childPath] = childId;
            documents.DocumentById[childId] = updated;

            if (uri is null || (childIsDir && UpdateChildren(documents, updated) is not OperationResult.Ok))
                result = OperationResult.PartialSuccess;
        }

        return result;
    }

    public static async Task<OperationResult> MoveFile(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        int folderId,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (!documents.DocumentById.TryGetValue(folderId, out var folder))
            return OperationResult.NotFound;

        if (folder.Result is not OperationResult.Ok)
            return folder.Result;

        if (folder.Type is not AgentDocumentIndex.DirectoryType)
            return OperationResult.NotADirectory;

        string newPath = folder.Path + doc.Name;

        if (newPath == doc.Path)
            return OperationResult.SameSourceAndDestination;

        if (documents.TryGetByPath(newPath, out _))
            return OperationResult.AlreadyExists;

        if (doc.Document!.Authority != folder.Document!.Authority)
            return OperationResult.CrossProviderMove;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        return await Guard.RunAsync(async () => {

            RestoreEntry entry = new(RestoreType.Moved, doc.Path, newPath);

            var save = await AddRestoreEntryAsync(documents, entry);

            if (save is not OperationResult.Ok)
                return save;

            string newName = Path.GetFileName(newPath);

            token.ThrowIfCancellationRequested();

            // If this throws, the outcome is unknown, so the entry stays.
            var movedUri = DocumentsContract.MoveDocument(
                resolver,
                doc.Document!,
                doc.ParentDocument!,
                folder.Document!);

            if (movedUri is null) {

                await RemoveRestoreEntryAsync(documents, entry);
                return OperationResult.IoError;
            }

            // Rebuild under the destination's tree, in case it's a different root.
            var newUri = DocumentsContract.BuildDocumentUriUsingTree(
                documents.TreeUrisByRootId[folder.RootId],
                DocumentsContract.GetDocumentId(movedUri)!);

            documents.Move(doc, folder, newPath, newUri!);
            return OperationResult.Ok;
        });
    }

    public static async Task<OperationResult> DeleteFile(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc)
            return check.Result;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        var backup = await BackupFile(doc, resolver);

        if (backup.Value is not { } backupPath)
            return backup.Result;

        return await Guard.RunAsync(async () => {

            RestoreEntry entry = new(RestoreType.Delete, doc.Path, backupPath);

            var save = await AddRestoreEntryAsync(documents, entry);

            if (save is not OperationResult.Ok) {

                // Nothing was deleted, so the backup is not needed.
                TryDeleteLocal(backupPath);
                return save;
            }

            token.ThrowIfCancellationRequested();

            // If this throws, the outcome is unknown, so the entry and backup stay.
            if (!DocumentsContract.DeleteDocument(resolver, doc.Document!)) {

                // Keep the backup if the saved list may still point to it.
                if (await RemoveRestoreEntryAsync(documents, entry) is OperationResult.Ok)
                    TryDeleteLocal(backupPath);

                return OperationResult.IoError;
            }

            documents.Remove(doc);
            return OperationResult.Ok;
        });
    }

    public static async Task<OperationResult> CreateDirectory(
        AgentDocumentIndex<Uri> documents,
        int parentId,
        string name,
        CancellationToken token) {

        if (!documents.DocumentById.TryGetValue(parentId, out var parent))
            return OperationResult.NotFound;

        if (parent.Result is not OperationResult.Ok)
            return parent.Result;

        if (parent.Type is not AgentDocumentIndex.DirectoryType)
            return OperationResult.NotADirectory;

        if (!TextValidator.IsValidDocumentName(name))
            return OperationResult.InvalidName;

        string newPath = parent.Path + name + "/";

        if (documents.TryGetByPath(newPath, out _))
            return OperationResult.AlreadyExists;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        return await Guard.RunAsync(async () => {

            RestoreEntry entry = new(RestoreType.Created, newPath, newPath);

            var save = await AddRestoreEntryAsync(documents, entry);

            if (save is not OperationResult.Ok)
                return save;

            token.ThrowIfCancellationRequested();

            // If this throws, the outcome is unknown, so the entry stays.
            var createdUri = DocumentsContract.CreateDocument(
                resolver,
                parent.Document!,
                DocumentsContract.Document.MimeTypeDir,
                name);

            if (createdUri is null) {

                await RemoveRestoreEntryAsync(documents, entry);
                return OperationResult.IoError;
            }

            documents.Add(parent, new(
                Id: documents.NextId(),
                RootId: parent.RootId,
                ParentDocument: parent.Document,
                Document: createdUri,
                Name: name,
                Type: AgentDocumentIndex.DirectoryType,
                Extension: string.Empty,
                Size: 0,
                Path: newPath,
                Result: OperationResult.Ok));

            return OperationResult.Ok;
        });
    }

    // Saved BEFORE the operation runs. An entry means "this may have happened".
    private static async Task<OperationResult> AddRestoreEntryAsync(
        AgentDocumentIndex<Uri> documents,
        RestoreEntry entry) {

        documents.RestoreEntries.Add(entry);

        var save = await SerializeRestoreEntriesAsync(documents);

        if (save is not OperationResult.Ok)
            documents.RestoreEntries.Remove(entry);

        return save;
    }

    // Only for operations known not to have happened.
    private static async Task<OperationResult> RemoveRestoreEntryAsync(
        AgentDocumentIndex<Uri> documents,
        RestoreEntry entry) {

        documents.RestoreEntries.Remove(entry);
        return await SerializeRestoreEntriesAsync(documents);
    }

    private static async Task<OperationResult> SerializeRestoreEntriesAsync(AgentDocumentIndex<Uri> documents)
        => await Guard.RunAsync(async () => {

            string tmpPath = _app.RestoreJson + ".tmp";

            await using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write)) {

                await JsonSerializer.SerializeAsync(stream, documents.RestoreEntries, WriteOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tmpPath, _app.RestoreJson, true);
            return OperationResult.Ok;
        });

    private static OperationOutcome<AgentDocument?> CheckDocument(
        AgentDocumentIndex<Uri> documents,
        int handleId) {

        if (!documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        // Keep the result that was stored in the cacher
        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentDocumentIndex.DirectoryType)
            return new(OperationResult.NotAFile, doc);
        else
            return new(OperationResult.NotADirectory, doc);
    }

    private static async Task<OperationOutcome<string?>> BackupFile(
        AgentDocument doc,
        ContentResolver resolver)
            => await Guard<string?>.RunAsync(async () => {

                string backupPath = Path.Combine(_app.RestoreDir, $"{Guid.NewGuid():N}.bak");

                try {

                    using Stream source = resolver.OpenInputStream(doc.Document!)
                        ?? throw new System.IO.IOException("Source stream is null");

                    await using var destination = new FileStream(
                        backupPath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        FileOptions.Asynchronous);

                    await source.CopyToAsync(destination);

                    // Make sure the copy is on disk before the original is deleted.
                    destination.Flush(flushToDisk: true);
                }
                catch {

                    TryDeleteLocal(backupPath);
                    throw;
                }

                return backupPath;
            });

    private static void TryDeleteLocal(string path) {

        try {

            File.Delete(path);
        }
        catch (System.Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException) {

            System.Diagnostics.Debug.WriteLine($"Cleanup failed: {ex.Message}");
        }
    }

    private static async Task<OperationResult> WriteReadFile(
        AgentDocument doc,
        string text)
            => await Guard.RunAsync(async () => {

                await File.WriteAllTextAsync(Path.Combine(_app.ReadFilesDir, $"{doc.Id}.txt"), text);
                return OperationResult.Ok;
            });
}
