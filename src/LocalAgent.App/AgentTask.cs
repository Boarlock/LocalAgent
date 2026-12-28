using LocalAgent.StateMachine;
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
    public string? ReadFile { get; private set; }

    private StatesEnum Phase => (StatesEnum)Machine.CurrentState!.Key.Value;
    private CancellationToken Token;
    private AgentToolCall? LastCall;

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

        foreach (var state in ModelStates.All)
            foreach (var step in Enum.GetValues<CycleEnum>())
                Machine.GetState(state).CreateState(step);
    }

    private void CacheDocuments(bool clearRestoredEntries) {

        CachedDocs = false;
        CacheIncomplete = false;

        try {

            Cacher.CacheEnumeratedDirectories(clearRestoredEntries);
        }
        catch (System.Exception ex) when (App.IsAbort(ex)) {

            CacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }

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

                // 3 parsing errors or 2 tool errors consecutively is a failure
                if (parseFailures > 2 || toolFailures > 1)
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

        Step(CycleEnum.AssemblingPrompt);

        bool think = Phase is StatesEnum.Deciding && ModelInfo.Profile.ThinkOnDecide;
        string turn = $"REQUEST:\n{UserPrompt}\nTREE:\n{GetDocumentManifest()}\nLOG:\n{Log}\n";

        Progress.Report(new(Status: "Thinking..."));

        var (modelPrompt, template) = ModelPrompts.GenerateModelMessage(
            machine: Machine,
            prompt: turn,
            enableThinking: think);

        string? grammar = template?
            .Replace("{files}", Documents.GetIds(GrammarType.Files))
            .Replace("{dirs}", Documents.GetIds(GrammarType.Dirs))
            .Replace("{items}", Documents.GetIds(GrammarType.Items));

        Step(CycleEnum.Generating);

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

    private static AgentToolCall? Parse(string reply) {

        if (string.IsNullOrWhiteSpace(reply) || reply.Contains('\n'))
            return null;

        string[] seperated = reply.Trim().Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);

        return seperated[0] switch {

            "done" when seperated.Length is 1
                => new(CommandType.Done),

            "ask" when seperated.Length is 2 && Unquote(seperated[1]) is { } question
                => new(CommandType.Ask, Text: question),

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
                Unquote(seperated[1]) is { } newName &&
                int.TryParse(seperated[2], out int parentId)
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

    private void AppendToLog(CommandType callType, OperationResult result, string context)
        => Log += $"Call: {callType}|Result: {result} - {context}\n";

    private async Task<OperationResult> PerformToolCall(AgentToolCall call) {

        switch (call.Type) {

            case CommandType.Read:
                var outcome = await Tools.ReadFile(call.Id, Token);

                if (outcome.Result is OperationResult.Ok)
                    ReadFile = outcome.Value;

                return outcome.Result;
            case CommandType.Delete:
                return await Tools.DeleteFile(call.Id, Token);
            case CommandType.Move:
                return await Tools.MoveFile(call.Id, call.DirId, Token);
            case CommandType.Rename:
                return await Tools.RenameFile(call.Id, call.Text!, Token);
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

        Step(CycleEnum.Parsing);

        var parsedCall = Parse(reply);

        if (parsedCall is null) {

            parseFailures++;
            AppendToLog(CommandType.Unknown, OperationResult.ParsingFailure, reply);
            return StatesEnum.Deciding;
        }

        parseFailures = 0;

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
        else
            toolFailures = 0;

        LastCall = null;
        return StatesEnum.Deciding;
    }

    private Task<StatesEnum> Compose()
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitApproval()
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitClarification()
        => throw new NotImplementedException();

    private void Go(StatesEnum next)
        => Machine.TransitionState(Machine.GetState(next));

    private void Step(CycleEnum step) {

        State state = Machine.CurrentState!;

        if (!state.StartState(step))
            state.TransitionState(state.GetState(step));
    }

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
