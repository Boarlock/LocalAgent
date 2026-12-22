using Java.Lang;
using MarkItDown.CSharp;
using LocalAgent.Core;
using Android.Content;
using Application = Android.App.Application;

namespace LocalAgent.App;

public sealed class AgentTaskTools(AgentTask parent) {

    private readonly AgentTask Parent = parent;

    private string ReadFilesPath
        => Parent.App.ReadFilesPath;

    public async Task<OperationOutcome<string?>> ReadDocument(int handleId) {

        if (!Parent.Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(OperationResult.NotFound, null);

        if (doc.Result is not OperationResult.Ok)
            return new(doc.Result, null);

        if (doc.Type is AgentTask.DirectoryType)
            return new(OperationResult.NotAFile, null);

        long availableMem = Runtime.GetRuntime()!.MaxMemory();
        long usedMem = Runtime.GetRuntime()!.TotalMemory()
            - Runtime.GetRuntime()!.FreeMemory();

        if (doc.Size != 0 && doc.Size > availableMem - usedMem)
            return new(OperationResult.TooLarge, null);

        ContentResolver resolver = Application.Context.ContentResolver!;

        var result = await AgentTask.GuardAsync<string?>(async () => {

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

        if (result.Value is { Length: 0 })
            return result with { Result = OperationResult.UnsupportedFormat };

        return result with { Result = await WriteDocument(doc, result.Value!, ReadFilesPath) };
    }

    public static async Task<OperationResult> WriteDocument(
        AgentDocument doc,
        string text,
        string path) {

        if (text is { Length: 0 })
            return OperationResult.InvalidArguments;

        string nameOnly = doc.Name.Replace(doc.Extension, "");

        return await AgentTask.GuardResultAsync(async () => {

            await File.WriteAllTextAsync(Path.Combine(path, nameOnly), text);

            return OperationResult.Ok;
        });
    }
}
