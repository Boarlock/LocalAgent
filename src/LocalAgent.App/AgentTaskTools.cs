using Android.Content;
using Android.Provider;
using Java.Lang;
using MarkItDown.CSharp;
using System.Text;
using System.Text.RegularExpressions;
using Application = Android.App.Application;

namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentTask parent, string tempDir) {

    private readonly AgentTask Parent = parent;

    private readonly string RestorePath = Path.Combine(tempDir, "Restore");
    private readonly string ReadFilesPath = Path.Combine(tempDir, "Read");

    private static readonly Regex InvalidCharsRegex = new(@"[\\/:*?""<>|\p{Cc}]", RegexOptions.Compiled);

    public async Task<OperationOutcome<string?>> ReadFile(int handleId) {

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

            // Guard handles the exception
            using Stream stream = resolver.OpenInputStream(doc.Document!)
                ?? throw new Java.Lang.IllegalStateException("Input stream is null");

            using var converter = new Converter();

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

        return result with { Result = await WriteDocument(doc, result.Value!, ReadFilesPath) };
    }

    public OperationResult RenameFile(
        int handleId,
        string name) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        if (ValidateFileName(name) is not { } newName)
            return OperationResult.InvalidArguments;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        return AgentTask.GuardResult(() => {

            var renamedUri = DocumentsContract.RenameDocument(
                resolver,
                doc.Document!,
                newName)
                ?? throw new System.IO.IOException("Document rename failed");

            string newPath = doc.Path[..(doc.Path.LastIndexOf('/') + 1)] + newName;

            Parent.Documents.RestoreEntries.Add(new(RestoreType.Rename, doc.Path, newName));
            Parent.Documents.IdByPath.Remove(doc.Path);
            Parent.Documents.IdByPath[newPath] = doc.Id;
            Parent.Documents.DocumentById[doc.Id] = doc with {

                Name = newName,
                Extension = Path.GetExtension(newName).TrimStart('.').ToLowerInvariant(),
                Path = newPath,
                Document = renamedUri
            };

            return OperationResult.Ok;
        });
    }

    public async Task<OperationResult> DeleteFile(int handleId) {

        var check = CheckFile(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        var backup = await BackupFile(doc, resolver);

        if (backup.Value is not { } path)
            return backup.Result;

        return AgentTask.GuardResult(() => {

            if (!DocumentsContract.DeleteDocument(resolver, doc.Document!))
                throw new System.IO.IOException("Document delete failed");

            Parent.Documents.RestoreEntries.Add(new(RestoreType.Delete, doc.Path, path));
            Parent.Documents.IdByPath.Remove(doc.Path);
            Parent.Documents.DocumentById.Remove(doc.Id);
            return OperationResult.Ok;
        });
    }

    private OperationOutcome<AgentDocument?> CheckFile(int handleId) {

        if (!Parent.Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        // Keep the result that was stored in the cacher
        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentTask.DirectoryType)
            return new (OperationResult.NotAFile, null);

        return new(OperationResult.Ok, doc);
    }

    private async Task<OperationOutcome<string?>> BackupFile(
        AgentDocument doc,
        ContentResolver resolver) {

        return await AgentTask.GuardAsync<string?>(async () => {

            using Stream source = resolver.OpenInputStream(doc.Document!)
                ?? throw new System.IO.IOException("Source stream is null");

            string backupPath = Path.Combine(RestorePath, $"{doc.Id}.bak");

            await using var destination = new FileStream(
                backupPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous);

            await source.CopyToAsync(destination);

            return backupPath;
        });
    }

    private static async Task<OperationResult> WriteDocument(
        AgentDocument doc,
        string text,
        string path) {

        if (text is { Length: 0 })
            return OperationResult.InvalidArguments;

        return await AgentTask.GuardResultAsync(async () => {

            await File.WriteAllTextAsync(Path.Combine(path, $"{doc.Id}.txt"), text);

            return OperationResult.Ok;
        });
    }

    private static string? ValidateFileName(string? fileName) {

        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        var trimmed = fileName.Trim();

        if (trimmed is "." or ".." ||
            InvalidCharsRegex.IsMatch(trimmed) ||
            trimmed.EndsWith('.') ||
            trimmed.EndsWith(' ') ||
            Encoding.UTF8.GetByteCount(trimmed) > 255)
            return null;

        return trimmed;
    }
}
