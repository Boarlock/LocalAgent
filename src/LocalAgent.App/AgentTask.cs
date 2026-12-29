using System.Diagnostics;
using System.Text;

namespace LocalAgent.App;

public sealed class AgentTask {

    public App App { get; }

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new();
    public ModelEntry ModelInfo { get; }

    public AgentDocumentIndex Documents { get; } = new();
    public AgentTaskDocumentCacher Cacher { get; }
    public AgentTaskTools Tools { get; }

    public string UserPrompt { get; }
    public IProgress<AgentUpdate> Progress { get; }

    public bool CachedDocs { get; private set; }
    public bool CacheIncomplete { get; private set; }
    public string Log { get; private set; } = "";
    public OperationOutcome<string?> ReadFile { get; private set; }

    private StatesEnum Phase => (StatesEnum)Machine.CurrentState!.Key.Value;
    private CancellationToken Token;
    private AgentTaskCall? LastCall;

    private int parseFailures;
    private int toolFailures;

    public AgentTask(
        App app,
        ModelEntry modelInfo,
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        App = app;

        Cacher = new(Documents);
        Tools = new(Documents, app.TempDir);

        ModelInfo = modelInfo;
        UserPrompt = userPrompt;
        Progress = progress;

        foreach (var state in Enum.GetValues<StatesEnum>())
            Machine.CreateState(state);
    }

    private void CacheDocuments(bool clearRestoredEntries) {

        CachedDocs = false;
        CacheIncomplete = false;

        try {

            Cacher.CacheEnumeratedDirectories(clearRestoredEntries);
        }
        catch (System.Exception ex) when (App.IsAbort(ex)) {

            AppendToLog(CommandType.System, ex.GetOperationResult(), $"Caching Unsuccessful: {ex.Message}");
            CacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }

        AppendToLog(CommandType.System, OperationResult.Ok, "Caching Successful");
        CachedDocs = true;
    }

    private string GetDocumentManifest() {

        StringBuilder sb = new();

        sb.AppendLine(CacheIncomplete
            ? "FILESYSTEM|incomplete"
            : "FILESYSTEM");

        foreach (AgentDocument root in Documents.Roots) {

            AppendManifest(sb, root, true);
        }

        return sb.ToString();
    }

    public async Task StartTask(CancellationToken token) {

        CacheDocuments(clearRestoredEntries: false);
        Machine.StartState(StatesEnum.Deciding);
        Token = token;

        try {

            while (Phase is not StatesEnum.Done) {

                token.ThrowIfCancellationRequested();

                // 3 errors consecutively is a failure
                if (parseFailures + toolFailures > 2)
                    Machine.TransitionState(Machine.GetState(StatesEnum.Failed));

                StatesEnum next = Phase switch {

                    StatesEnum.Deciding => await Decide(),
                    StatesEnum.Executing => await Execute(),
                    StatesEnum.Composing => await Compose(),
                    StatesEnum.AwaitingApproval => await AwaitApproval(),
                    StatesEnum.AwaitingClarification => await AwaitClarification(),

                    StatesEnum.Cancelled => throw new OperationCanceledException(),
                    StatesEnum.Failed => throw new InvalidOperationException(),
                    _ => throw new InvalidOperationException()
                };

                Go(next);
            }

            // Operation is done now, do stuff
        }
        // Machine blocks transitions when already in them so using Go here is fine
        catch (OperationCanceledException) {

            Go(StatesEnum.Cancelled);
            throw;
        }
        catch {

            Go(StatesEnum.Failed);
            throw;
        }
        finally { /*report, audit log, clear Temp / Read(was Completing) */ }
    }

    private async Task<OperationOutcome<string?>> DecidePromptModel() {

        string turn =
            $"REQUEST:\n" +
            $"{UserPrompt}\n" +
            $"TREE:\n" +
            $"{GetDocumentManifest()}\n" +
            $"LOG:\n" +
            $"{Log}\n";

        Progress.Report(new(Status: "Thinking..."));

        var (modelPrompt, template) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Deciding,
            prompt: turn,
            enableThinking: true);

        string? grammar = template?
            .Replace("{files}", Documents.GetIds(GrammarType.Files))
            .Replace("{dirs}", Documents.GetIds(GrammarType.Dirs))
            .Replace("{items}", Documents.GetIds(GrammarType.Items));

        return await Guard<string?>.RunAsync(
            () => App.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 256,
                grammar: grammar,
                token: Token,
                progress: Progress),
            rethrowAbort: true);
    }

    private static AgentTaskCall? Parse(string reply) {

        reply = reply.Trim();

        if (reply.Length == 0 || reply.Contains('\n'))
            return null;

        string[] seperated = reply.Trim().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

        return seperated[0] switch {

            "done" when seperated.Length is 1
                => new(CommandType.Done),

            "ask" when seperated.Length is 1
                => new(CommandType.Ask),

            "answer" when seperated.Length is 1
                => new(CommandType.Answer),

            "read" when seperated.Length is 2 && int.TryParse(seperated[1], out int readId)
                => new(CommandType.Read, readId),

            "del" when seperated.Length is 2 && int.TryParse(seperated[1], out int deleteId)
                => new(CommandType.Delete, deleteId),

            "mov" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int moveId) &&
                int.TryParse(seperated[2], out int dirId)
                    => new(CommandType.Move, moveId, dirId),

            "rename" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int renameId) &&
                Unquote(seperated[2]) is { } name
                    => new(CommandType.Rename, renameId, 0, name),

            "mkdir" when seperated.Length is 3 &&
                int.TryParse(seperated[1], out int parentId) &&
                Unquote(seperated[2]) is { } newName
                    => new(CommandType.MakeDirectory, 0, parentId, newName),

            _ => null
        };
    }

    private static string? Unquote(string name) {

        name = name.Trim();

        return (name.Length > 2 &&
                name[0] == '"' &&
                name[^1] == '"')
                    ? name[1..^1]
                    : null;
    }

    private void AppendToLog(
        CommandType callType,
        OperationResult result,
        string context)
        => Log += $"Call: {callType}|Result: {result} - {context}\n";

    private async Task<OperationResult> PerformToolCall(AgentTaskCall call) {

        switch (call.Type) {

            case CommandType.Read:
                var outcome = await Tools.ReadFile(call.Id, Token);

                // Partial means backup couldn't be stored 
                if (outcome.Result is
                    OperationResult.Ok or
                    OperationResult.PartialSuccess)
                    ReadFile = outcome;

                return outcome.Result;
            case CommandType.Delete:
                return await Tools.DeleteFile(call.Id, Token);
            case CommandType.Move:
                return await Tools.MoveFile(call.Id, call.DirId, Token);
            case CommandType.Rename:
                var result = await Tools.RenameDocument(call.Id, call.Text!, Token);

                if (result is OperationResult.PartialSuccess) {

                    CacheDocuments(clearRestoredEntries: false);

                    if (CacheIncomplete)
                        throw new AgentTaskException(OperationResult.GeneralFailure);

                    return OperationResult.Ok;
                }

                return result;
            case CommandType.MakeDirectory:
                return await Tools.CreateDirectory(call.DirId, call.Text!, Token);

            default:
                throw new InvalidOperationException($"Unexpected command type: {call.Type}");
        };
    }

    private async Task<StatesEnum> Decide() {

        var replyOutcome = await DecidePromptModel();

        if (replyOutcome.Value is not { } reply)
            throw replyOutcome.Result.ToException();

        var parsedCall = Parse(reply);

        if (parsedCall is null) {

            parseFailures++;
            AppendToLog(CommandType.Unknown, OperationResult.ParsingFailure, reply);
            return StatesEnum.Deciding;
        }

        parseFailures = 0;
        toolFailures = 0;

        if (parsedCall.Type is
            CommandType.Done or
            CommandType.Ask or
            CommandType.Answer)
            return CommandTypeToPhase(parsedCall.Type);

        LastCall = parsedCall;
        return StatesEnum.Executing;
    }

    private async Task<StatesEnum> Execute() {

        if (LastCall is null)
            return StatesEnum.Failed;

        var operationCall = await PerformToolCall(LastCall);

        string context = string.Join(" | ", new[] {
            LastCall.Id is not 0 ? $"Id: {LastCall.Id}" : null,
            LastCall.Text,
            LastCall.DirId is not 0 ? $"DirId: {LastCall.DirId}" : null
        }.Where(x => x is not null));

        AppendToLog(LastCall.Type, operationCall, context);

        if (operationCall is not OperationResult.Ok)
            toolFailures++;
        else {

            parseFailures = 0;
            toolFailures = 0;
        }

        LastCall = null;
        return StatesEnum.Deciding;
    }

    private async Task<StatesEnum> Compose() {

        // keep file text from closing the chat turn
        string file = (ReadFile.Value ?? "").Replace("<|", "< |");
        file = App.Link.SpanTokens(file, 1500).ToString(); // starting budget

        string turn =
            $"REQUEST:\n" +
            $"{UserPrompt}\n" +
            $"TREE:\n" +
            $"{GetDocumentManifest()}\n" +
            $"LOG:\n" +
            $"{Log}\n" +
            $"FILE:\n" +
            $"{file}";

        var (modelPrompt, _) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Composing,
            prompt: turn,
            enableThinking: false);

        Progress.Report(new(Status: "Writing..."));

        var outcome = await Guard<string?>.RunAsync(
            () => App.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 512,
                grammar: null,
                Token,
                Progress),
            rethrowAbort: true);

        if (outcome.Value is not { } reply)
            throw outcome.Result.ToException();

        Progress.Report(new(Output: reply.Trim()));
        return StatesEnum.Deciding;
    }

    private Task<StatesEnum> AwaitApproval()
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitClarification()
        => throw new NotImplementedException();

    private void Go(StatesEnum next)
        => Machine.TransitionState(Machine.GetState(next));

    private void AppendManifest(
        StringBuilder sb,
        AgentDocument parent,
        bool isRoot) {

        bool notOk = parent.Result is not OperationResult.Ok;

        string type;

        if (notOk)
            type = $"error:{parent.Result}";
        else {

            if (isRoot)
                type = "root";
            else
                type = (parent.Type is AgentDocumentIndex.DirectoryType) ? "dir" : "file";
        }

        sb.AppendLine($"{parent.Id}|{parent.Path}|{type}");

        if (notOk || parent.Type is not AgentDocumentIndex.DirectoryType)
            return;

        if (!Documents.ChildrenByParentId.TryGetValue(parent.Id, out var children))
            return;

        foreach (int childId in children) {

            if (!Documents.DocumentById.TryGetValue(childId, out var doc))
                continue;

            AppendManifest(sb, doc, false);
        }
    }

    private static StatesEnum CommandTypeToPhase(CommandType type)
        => type switch {

            CommandType.Done => StatesEnum.Done,
            CommandType.Ask => StatesEnum.AwaitingClarification,
            CommandType.Answer => StatesEnum.Composing,
            _ => throw new InvalidOperationException($"Unexpected command type: {type}")
        };
}
