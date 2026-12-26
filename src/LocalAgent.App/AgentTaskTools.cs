using Android.Content;
using Android.Provider;
using Java.Lang;
using MarkItDown.CSharp;
using System.Text.Json;
using Application = Android.App.Application;

namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentDocumentIndex documents, string tempDir) {

    public AgentDocumentIndex Documents { get; } = documents;

    private readonly JsonSerializerOptions WriteOptions = new() {

        WriteIndented = true
    };

    private readonly string RestoreJson = Path.Combine(tempDir, "restore_entries.json");
    private readonly string RestorePath = Path.Combine(tempDir, "Restore");
    private readonly string ReadFilesPath = Path.Combine(tempDir, "Read");

    public async Task<OperationOutcome<string?>> ReadFile(
        int handleId,
        CancellationToken token) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return new(check.Result, null);

        // Make sure enough memory exists to read file into memory (estimate not accurate)
        long availableMem = Runtime.GetRuntime()!.MaxMemory();
        long usedMem = Runtime.GetRuntime()!.TotalMemory()
            - Runtime.GetRuntime()!.FreeMemory();

        if (doc.Size != 0 && doc.Size > availableMem - usedMem)
            return new(OperationResult.TooLarge, null);

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        var result = await AgentTask.GuardAsync<string?>(async () => {

            token.ThrowIfCancellationRequested();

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

        return result with { Result = await WriteReadFile(doc, result.Value!, ReadFilesPath) };
    }

    public async Task<OperationResult> RenameFile(
        int handleId,
        string newName,
        CancellationToken token) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (!TextValidator.IsValidFileName(newName))
            return OperationResult.InvalidName;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        string newPath = doc.Path[..(doc.Path.LastIndexOf('/') + 1)] + newName;

        if (Documents.IdByPath.ContainsKey(newPath))
            return OperationResult.AlreadyExists;

        return await AgentTask.GuardResultAsync(async () => {

            RestoreEntry entry = new(RestoreType.Rename, doc.Path, newPath);

            var save = await AddRestoreEntryAsync(entry);

            if (save is not OperationResult.Ok)
                return save;

            token.ThrowIfCancellationRequested();

            // If this throws, the outcome is unknown, so the entry stays.
            var renamedUri = DocumentsContract.RenameDocument(
                resolver,
                doc.Document!,
                newName);

            if (renamedUri is null) {

                await RemoveRestoreEntryAsync(entry);
                return OperationResult.IoError;
            }

            Documents.IdByPath.Remove(doc.Path);
            Documents.IdByPath[newPath] = doc.Id;

            Documents.DocumentById[doc.Id] = doc with {

                Name = newName,
                Extension = Path.GetExtension(newName).TrimStart('.').ToLowerInvariant(),
                Path = newPath,
                Document = renamedUri
            };

            return OperationResult.Ok;
        });
    }

    public async Task<OperationResult> MoveFile(
        int handleId,
        string folderPath,
        CancellationToken token) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (!Documents.TryGetByPath(folderPath, out var folder) || folder is null)
            return OperationResult.PathNotFound;

        if (folder.Result is not OperationResult.Ok)
            return folder.Result;

        if (folder.Type is not AgentTask.DirectoryType)
            return OperationResult.NotADirectory;

        string newPath = folder.Path + doc.Name;

        if (newPath == doc.Path)
            return OperationResult.SameSourceAndDestination;

        if (Documents.TryGetByPath(newPath, out _))
            return OperationResult.AlreadyExists;

        if (doc.Document!.Authority != folder.Document!.Authority)
            return OperationResult.CrossProviderMove;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        return await AgentTask.GuardResultAsync(async () => {

            RestoreEntry entry = new(RestoreType.Moved, doc.Path, newPath);

            var save = await AddRestoreEntryAsync(entry);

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

                await RemoveRestoreEntryAsync(entry);
                return OperationResult.IoError;
            }

            // Rebuild under the destination's tree, in case it's a different root.
            var newUri = DocumentsContract.BuildDocumentUriUsingTree(
                Documents.TreeUrisByRootId[folder.RootId],
                DocumentsContract.GetDocumentId(movedUri)!);

            Documents.Move(doc, folder, newPath, newUri!);
            return OperationResult.Ok;
        });
    }

    public async Task<OperationResult> DeleteFile(
        int handleId,
        CancellationToken token) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        var backup = await BackupFile(doc, resolver);

        if (backup.Value is not { } backupPath)
            return backup.Result;

        return await AgentTask.GuardResultAsync(async () => {

            RestoreEntry entry = new(RestoreType.Delete, doc.Path, backupPath);

            var save = await AddRestoreEntryAsync(entry);

            if (save is not OperationResult.Ok) {

                // Nothing was deleted, so the backup is not needed.
                TryDeleteLocal(backupPath);
                return save;
            }

            token.ThrowIfCancellationRequested();

            // If this throws, the outcome is unknown, so the entry and backup stay.
            if (!DocumentsContract.DeleteDocument(resolver, doc.Document!)) {

                // Keep the backup if the saved list may still point to it.
                if (await RemoveRestoreEntryAsync(entry) is OperationResult.Ok)
                    TryDeleteLocal(backupPath);

                return OperationResult.IoError;
            }

            Documents.Remove(doc);
            return OperationResult.Ok;
        });
    }

    public async Task<OperationResult> CreateDirectory(
        string folderPath,
        CancellationToken token) {

        string normalizedPath = folderPath.Trim().TrimEnd('/'); // Removes whitespace and trailing '/'
        int lastSeperatorIndex = normalizedPath.LastIndexOf('/');

        // No slash means a new root, which only the user can grant
        if (lastSeperatorIndex < 0)
            return OperationResult.PathNotAllowed;

        if (!Documents.TryGetByPath(normalizedPath[..lastSeperatorIndex], out var parent) || parent is null)
            return OperationResult.PathNotFound;

        if (parent.Result is not OperationResult.Ok)
            return parent.Result;

        if (parent.Type is not AgentTask.DirectoryType)
            return OperationResult.NotADirectory;

        string name = normalizedPath[(lastSeperatorIndex + 1)..];

        if (!TextValidator.IsValidFileName(name))
            return OperationResult.InvalidName;

        string newPath = parent.Path + name + "/";

        if (Documents.TryGetByPath(newPath, out _))
            return OperationResult.AlreadyExists;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        return await AgentTask.GuardResultAsync(async () => {

            RestoreEntry entry = new(RestoreType.Created, newPath, newPath);

            var save = await AddRestoreEntryAsync(entry);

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

                await RemoveRestoreEntryAsync(entry);
                return OperationResult.IoError;
            }

            Documents.Add(parent, new(
                Id: Documents.NextId(),
                RootId: parent.RootId,
                ParentDocument: parent.Document,
                Document: createdUri,
                Name: name,
                Type: AgentTask.DirectoryType,
                Extension: string.Empty,
                Size: 0,
                Path: newPath,
                Result: OperationResult.Ok));

            return OperationResult.Ok;
        });
    }

    // Saved BEFORE the operation runs. An entry means "this may have happened".
    private async Task<OperationResult> AddRestoreEntryAsync(RestoreEntry entry) {

        Documents.RestoreEntries.Add(entry);

        var save = await SerializeRestoreEntriesAsync();

        if (save is not OperationResult.Ok)
            Documents.RestoreEntries.Remove(entry);

        return save;
    }

    // Only for operations known not to have happened.
    private async Task<OperationResult> RemoveRestoreEntryAsync(RestoreEntry entry) {

        Documents.RestoreEntries.Remove(entry);
        return await SerializeRestoreEntriesAsync();
    }

    private async Task<OperationResult> SerializeRestoreEntriesAsync()
        => await AgentTask.GuardResultAsync(async () => {

            string tmpPath = RestoreJson + ".tmp";

            await using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write)) {

                await JsonSerializer.SerializeAsync(stream, Documents.RestoreEntries, WriteOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(tmpPath, RestoreJson, true);
            return OperationResult.Ok;
        });

    private OperationOutcome<AgentDocument?> CheckFile(int handleId) {

        if (!Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        // Keep the result that was stored in the cacher
        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentTask.DirectoryType)
            return new(OperationResult.NotAFile, null);

        return new(OperationResult.Ok, doc);
    }

    private async Task<OperationOutcome<string?>> BackupFile(
        AgentDocument doc,
        ContentResolver resolver)
            => await AgentTask.GuardAsync<string?>(async () => {

                string backupPath = Path.Combine(RestorePath, $"{Guid.NewGuid():N}.bak");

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
        string text,
        string path)
            => await AgentTask.GuardResultAsync(async () => {

                await File.WriteAllTextAsync(Path.Combine(path, $"{doc.Id}.txt"), text);
                return OperationResult.Ok;
            });
}
