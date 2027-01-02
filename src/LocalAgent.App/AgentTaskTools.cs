using Android.Provider;
using MarkItDown.CSharp;
using System.Text.Json;

namespace LocalAgent.App;

public static class AgentTaskTools {

    private static readonly App _app;

    static AgentTaskTools() {

        _app = (App)MauiControlsApp.Current!;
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

        if (doc.Size is 0)
            return new(OperationResult.Ok, "**EMPTY**");

        bool isText =
            doc.Type.StartsWith("text/", StringComparison.OrdinalIgnoreCase) ||
            doc.Extension.Equals("txt", StringComparison.OrdinalIgnoreCase);

        var result = await Guard<string?>.RunAsync(async () => {

            token.ThrowIfCancellationRequested();

            using Stream stream = AndroidApp.Context.ContentResolver!.OpenInputStream(doc.Document!)
                ?? throw OperationResult.ProviderUnavailable.ToException(token);

            if (isText) {

                using StreamReader reader = new(stream);
                return await reader.ReadToEndAsync(token);
            }

            using var converter = new Converter();

            token.ThrowIfCancellationRequested();

            var converted = await converter.ConvertStreamAsync(
                stream,
                new StreamInfo {

                    FileName = doc.Name,
                    Extension = doc.Extension
                },
                cancellationToken: token);

            return converted.TextContent;
        });

        // Check result first for specific failures
        if (result.Result is not OperationResult.Ok)
            return result;

        // If text is null conversion failed
        if (result.Value is null)
            return result with {

                Result = OperationResult.UnsupportedFormat
            };

        if (result.Value.IsWhiteSpace())
            return result with {

                Value = "**EMPTY**"
            };

        return result with {

            Value = $"{doc.Name}{(doc.Extension is "" ? string.Empty : "." + doc.Extension)}: {result}"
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
        if (!isDirectory &&
            doc.Extension.Length > 0 &&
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

        if (documents.PathExist(newPath))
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
        CancellationToken token)
        => await Guard.RunAsync(async () => {

            Uri? renamed = null;

            var opResult = await SaveRestoreWrapper(
                documents,
                new(RestoreType.Rename, doc.Path, newPath),
                () => (renamed = DocumentsContract.RenameDocument(
                    AndroidApp.Context.ContentResolver!,
                    doc.Document!,
                    newName)) is not null,
                token);

            if (opResult is OperationResult.Ok)
                documents.UpdateDocument(doc with {

                    Name = newName,
                    Path = newPath,
                    Document = renamed
                });

            return opResult;
        });
    
    public static async Task<OperationResult> MoveDocument(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        int folderId,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (documents.RootIds.Contains(doc.Id))
            return OperationResult.CannotModifyRoot;

        if (!documents.DocumentById.TryGetValue(folderId, out var folder))
            return OperationResult.NotFound;

        if (folder.Result is not OperationResult.Ok)
            return folder.Result;

        if (folder.Type is not AgentDocumentIndex.DirectoryType)
            return OperationResult.NotADirectory;

        bool isDirectory = doc.Type is AgentDocumentIndex.DirectoryType;

        if (isDirectory && folder.Path.StartsWith(doc.Path, StringComparison.Ordinal))
            return OperationResult.DestinationInsideSource;

        string newPath = folder.Path + doc.Name + (isDirectory ? "/" : "");

        if (newPath == doc.Path)
            return OperationResult.SameSourceAndDestination;

        if (documents.PathExist(newPath))
            return OperationResult.AlreadyExists;

        if (doc.Document!.Authority != folder.Document!.Authority)
            return OperationResult.CrossProviderMove;

        var result = await MoveCore(documents, doc, folder, newPath, token);

        if (result is not OperationResult.Ok || !isDirectory)
            return result;

        return UpdateChildren(documents, documents.DocumentById[doc.Id]);
    }

    private static async Task<OperationResult> MoveCore(
        AgentDocumentIndex<Uri> documents,
        AgentDocument doc,
        AgentDocument folder,
        string newPath,
        CancellationToken token)
        => await Guard.RunAsync(async () => {

            Uri? moved = null;

            var result = await SaveRestoreWrapper(
                documents,
                new(RestoreType.Moved, doc.Path, newPath),
                () => (moved = DocumentsContract.MoveDocument(
                    AndroidApp.Context.ContentResolver!,
                    doc.Document!,
                    doc.ParentDocument!,
                    folder.Document!)) is not null,
                token);

            if (result is OperationResult.Ok) {

                // Rebuild under the destination's tree, in case it's a different root.
                var newUri = DocumentsContract.BuildDocumentUriUsingTree(
                    documents.TreeUrisByRootId[folder.RootId],
                    DocumentsContract.GetDocumentId(moved)!);

                documents.UpdateDocument(doc with {

                    RootId = folder.RootId,
                    ParentDocument = folder.Document,
                    Document = newUri,
                    Path = newPath
                });

                documents.Reparent(doc.Id, folder.Id);
            }

            return result;
        });

    public static async Task<OperationResult> DeleteDocument(
        AgentDocumentIndex<Uri> documents,
        int handleId,
        CancellationToken token) {

        var check = CheckDocument(documents, handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (documents.RootIds.Contains(doc.Id))
            return OperationResult.CannotModifyRoot;

        bool isDirectory = doc.Type is AgentDocumentIndex.DirectoryType;
        string backupPath = Path.Combine(_app.RestoreDir, $"{Guid.NewGuid():N}");
        OperationResult result;

        if (isDirectory) {

            Directory.CreateDirectory(backupPath);
            result = await BackupChildren(documents, doc, backupPath, token);
        }
        else
            result = await BackupFile(doc, backupPath);
        
        if (result is not OperationResult.Ok) {

            TryDeleteLocal(backupPath);
            return result;
        }

        return await Guard.RunAsync(async () => {

            var result = await SaveRestoreWrapper(
                documents,
                new(RestoreType.Delete, doc.Path, backupPath),
                () => DocumentsContract.DeleteDocument(AndroidApp.Context.ContentResolver!, doc.Document!),
                token,
                () => TryDeleteLocal(backupPath));

            if (result is OperationResult.Ok)
                documents.Remove(doc);

            return result;
        });
    }

    private static async Task<OperationResult> BackupChildren(
        AgentDocumentIndex<Uri> documents,
        AgentDocument parent,
        string parentBackupPath,
        CancellationToken token) {

        if (!documents.ChildrenByParentId.TryGetValue(parent.Id, out var childIds) ||
            childIds.Count == 0)
            return OperationResult.Ok;

        foreach (int childId in childIds) {

            token.ThrowIfCancellationRequested();

            var check = CheckDocument(documents, childId);

            if (check.Value is not { } child)
                return check.Result;

            string backupPath = Path.Combine(parentBackupPath, Path.GetFileName(child.Path.TrimEnd('/')));
            OperationResult result;

            if (child.Type is AgentDocumentIndex.DirectoryType) {

                Directory.CreateDirectory(backupPath);
                result = await BackupChildren(documents, child, backupPath, token);
            }
            else
                result = await BackupFile(child, backupPath);
            
            if (result is not OperationResult.Ok)
                return result;
        }

        return OperationResult.Ok;
    }

    private static async Task<OperationResult> BackupFile(
        AgentDocument doc,
        string backupPath)
        => await Guard.RunAsync(async () => {

            using Stream source = AndroidApp.Context.ContentResolver!.OpenInputStream(doc.Document!)
                    ?? throw new AgentTaskException(OperationResult.IoError);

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

            return OperationResult.Ok;
        });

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

        if (documents.PathExist(newPath))
            return OperationResult.AlreadyExists;

        return await Guard.RunAsync(async () => {

            Uri? created = null;

            var result = await SaveRestoreWrapper(
                documents,
                new(RestoreType.Created, newPath, newPath),
                () => (created = DocumentsContract.CreateDocument(
                AndroidApp.Context.ContentResolver!,
                parent.Document!,
                DocumentsContract.Document.MimeTypeDir,
                name)) is not null,
                token);

            if (result is OperationResult.Ok) {

                documents.Add(parent, new(
                Id: documents.NextId(),
                RootId: parent.RootId,
                ParentDocument: parent.Document,
                Document: created,
                Name: name,
                Type: AgentDocumentIndex.DirectoryType,
                Extension: string.Empty,
                Size: 0,
                Path: newPath,
                Result: OperationResult.Ok));
            }

            return result;
        });
    }

    private static OperationOutcome<AgentDocument?> CheckDocument(
        AgentDocumentIndex<Uri> documents,
        int handleId) {

        if (!documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentDocumentIndex.DirectoryType)
            return new(OperationResult.NotAFile, doc);
        else
            return new(OperationResult.NotADirectory, doc);
    }

    private static async Task<OperationResult> SaveRestoreWrapper(
        AgentDocumentIndex<Uri> documents,
        RestoreEntry entry,
        Func<bool> operation,
        CancellationToken token,
        Action? onFaileToSave = null)
        => await Guard.RunAsync(async () => {

            // Check before saving, so a cancel leaves no entry behind
            token.ThrowIfCancellationRequested();

            documents.RestoreEntries.Add(entry);

            var save = await SerializeRestoreEntriesAsync(documents);

            if (save is not OperationResult.Ok) {

                documents.RestoreEntries.Remove(entry);
                onFaileToSave?.Invoke();
                return save;
            }

            // If this throws, the outcome is unknown, so the entry stays
            if (operation())
                return OperationResult.Ok;

            documents.RestoreEntries.Remove(entry);

            if (await SerializeRestoreEntriesAsync(documents) is OperationResult.Ok)
                onFaileToSave?.Invoke();

            return OperationResult.IoError;
        });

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

            using var cursor = AndroidApp.Context.ContentResolver!.Query(childrenUri, Projection, null, null, null);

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

                    RootId = parent.RootId,
                    ParentDocument = parent.Document,
                    Path = parent.Path
                };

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

                RootId = parent.RootId,
                ParentDocument = parent.Document,
                Document = uri,
                Path = childPath,
                Result = uri is null ? OperationResult.NotFound : child.Result
            };

            documents.UpdateDocument(updated);

            if (uri is null || (childIsDir && UpdateChildren(documents, updated) is not OperationResult.Ok))
                result = OperationResult.PartialSuccess;
        }

        return result;
    }

    private static void TryDeleteLocal(string path) {

        var result = Guard.Run(() => {

            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            else
                File.Delete(path);

            return OperationResult.Ok;
        });

        if (result is not OperationResult.Ok)
            DebugLog.Transcript(App.AppId, "TASKTOOLS", "DELETE FAIL", result.ToString());
    }
}
