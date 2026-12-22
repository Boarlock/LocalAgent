using MarkItDown.CSharp;
using LocalAgent.Core;
using Android.Content;
using Application = Android.App.Application;

namespace LocalAgent.App;

public record struct FileResult(string Content, ToolResult Result);

public sealed class AgentTaskTools(AgentTask parent) {

    private readonly AgentTask Parent = parent;

    public async Task<FileResult> ReadDocument(int handleId) {

        if (!Parent.Documents.DocumentById.TryGetValue(handleId, out var doc))
            return new(string.Empty, ToolResult.NotFound);

        if (doc.Document is null)
            return new(string.Empty, ToolResult.GeneralFailure);

        if (doc.Type is AgentTask.DirectoryType)
            return new(string.Empty, ToolResult.NotAFile);

        ContentResolver resolver = Application.Context.ContentResolver!;

        try {

            using Stream? stream = resolver.OpenInputStream(doc.Document);

            if (stream is null)
                return new(string.Empty, ToolResult.GeneralFailure);

            using var converter = new Converter();

            var result = await converter.ConvertStreamAsync(
                stream,
                new StreamInfo {

                    FileName = doc.Name,
                    Extension = doc.Extension
                });

            return new(result.Markdown, ToolResult.Ok);
        }
        catch (System.Exception ex) {

            return new(string.Empty, GetToolResult(ex));
        }
    }

    private static ToolResult GetToolResult(System.Exception ex) {

        return ex switch {

            System.Security.SecurityException =>
                ToolResult.PermissionDenied,

            Java.Lang.SecurityException =>
                ToolResult.PermissionDenied,

            System.OperationCanceledException =>
                ToolResult.Cancelled,

            Android.OS.OperationCanceledException =>
                ToolResult.Cancelled,

            Android.Database.SQLException =>
                ToolResult.IoError,

            Android.OS.RemoteException =>
                ToolResult.ProviderUnavailable,

            System.OutOfMemoryException =>
                ToolResult.OutOfMemory,

            _ => ToolResult.GeneralFailure
        };
    }
}
