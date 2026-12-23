using Java.Lang;
using MarkItDown.CSharp;
using Android.Content;
using Application = Android.App.Application;
using Android.Provider;
using CommunityToolkit.HighPerformance.Helpers;

namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentTask parent, string tempDir) {

    private readonly AgentTask Parent = parent;

    private readonly string RestorePath = Path.Combine(tempDir, "Restore");
    private readonly string ReadFilesPath = Path.Combine(tempDir, "Read");

    public async Task<OperationOutcome<string?>> ReadDocument(int handleId) {

        var check = CheckDocument(handleId);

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

    public async Task<OperationResult> RenameDocument(
        int handleId,
        string newName) {

        var check = CheckDocument(handleId);

        if (check.Value is not { } doc)
            return check.Result;

        ContentResolver resolver = Application.Context.ContentResolver!
            ?? throw new InvalidOperationException("ContentResolver unavailable.");

        var backup = await BackupDocument(doc, resolver);

        if (backup is not OperationResult.Ok)
            return backup;

        return AgentTask.GuardResult(() => {

            var renamedUri = DocumentsContract.RenameDocument(
                resolver,
                doc.Document!,
                newName)
                ?? throw new IOException("Document rename failed");

            Parent.Documents.DocumentById[doc.Id] = doc with {

                Name = newName,
                Document = renamedUri
            };

            return OperationResult.Ok;
        });
    }

    private OperationOutcome<AgentDocument?> CheckDocument(
        int handleId,
        bool dirType = false) {

        if (!Parent.Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        // Keep the result that was stored in the cacher
        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        bool documentDir = doc.Type is AgentTask.DirectoryType;

        if (dirType && !documentDir)
            return new(OperationResult.NotADirectory, null);

        if (!dirType && documentDir)
            return new (OperationResult.NotAFile, null);

        return new(OperationResult.Ok, doc);
    }

    private async Task<OperationResult> BackupDocument(
        AgentDocument doc,
        ContentResolver resolver) {

        return await AgentTask.GuardResultAsync(async () => {

            using Stream source = resolver.OpenInputStream(doc.Document!)
                ?? throw new IOException("Source stream is null");

            string backupPath = Path.Combine(RestorePath, $"{doc.Id}.bak");

            await using var destination = new FileStream(
                backupPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous);

            await source.CopyToAsync(destination);

            return OperationResult.Ok;
        });
    }

    public static async Task<OperationResult> WriteDocument(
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
}
