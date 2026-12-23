using Java.Lang;
using MarkItDown.CSharp;
using LocalAgent.Core;
using Android.Content;
using Application = Android.App.Application;

namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentTask parent, string tempDir) {

    private readonly AgentTask Parent = parent;

    private readonly string ReadFilesPath = Path.Combine(tempDir, "Read");

    public async Task<OperationOutcome<string?>> ReadDocument(int handleId) {

        if (!Parent.Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        // Keep the result that was stored in the cacher
        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentTask.DirectoryType)
            return new(OperationResult.NotAFile, null);

        // Make sure enough memory exists to read file inot memory (estimate not accurate)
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

    public static async Task<OperationResult> WriteDocument(
        AgentDocument doc,
        string text,
        string path) {

        if (text is { Length: 0 })
            return OperationResult.InvalidArguments;

        return await AgentTask.GuardResultAsync(async () => {

            await File.WriteAllTextAsync(Path.Combine(path, $"{doc.Id}.md"), text);

            return OperationResult.Ok;
        });
    }
}
