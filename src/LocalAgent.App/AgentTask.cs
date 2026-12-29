using System.Diagnostics;

namespace LocalAgent.App;

public sealed class AgentTask {

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;

    private readonly App _app;
    private readonly ModelEntry _modelInfo;
    private readonly string _userPrompt;
    private readonly IProgress<AgentUpdate> _progress;
    private readonly AgentDocumentIndex _documents = new();
    private readonly Machine _machine = new();
    public StatesEnum Phase => (StatesEnum)_machine.CurrentState!.Key.Value;
    private bool _cachedDocs;
    private bool _cacheIncomplete;
    private int _parseFailures;
    private int _toolFailures;
    private CancellationToken _token;

    private AgentTaskCall? _lastCall;
    private string _log = "";
    private OperationOutcome<string?> _readFile;

    public AgentTask(
        App app,
        ModelEntry modelInfo,
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        _app = app;
        _modelInfo = modelInfo;
        _userPrompt = userPrompt;
        _progress = progress;

        foreach (var state in Enum.GetValues<StatesEnum>())
            _machine.CreateState(state);
    }

    private void CacheDocuments(bool clearRestoredEntries) {

        _cachedDocs = false;
        _cacheIncomplete = false;

        try {

            AgentTaskDocumentCacher.CacheEnumeratedDirectories(_documents, clearRestoredEntries);
        }
        catch (System.Exception ex) when (ExceptionExtensions.IsAbort(ex)) {

            _cacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }

        _cachedDocs = true;
    }

    public async Task StartTask(CancellationToken token) {

        CacheDocuments(clearRestoredEntries: false);
        _machine.StartState(StatesEnum.Deciding);
        _token = token;

        try {

            while (Phase is not StatesEnum.Done) {

                token.ThrowIfCancellationRequested();

                // 3 errors consecutively is a failure
                if (_parseFailures + _toolFailures > 2)
                    _machine.TransitionState(_machine.GetState(StatesEnum.Failed));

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

    private async Task<OperationResult> PerformToolCall(AgentTaskCall call) {

        switch (call.Type) {

            case CommandType.Read:
                var outcome = await AgentTaskTools.ReadFile(_documents, call.Id, _token);

                // Partial means backup couldn't be stored 
                if (outcome.Result is OperationResult.Ok or OperationResult.PartialSuccess) {

                    _readFile = outcome;
                    return OperationResult.Ok;
                }

                return outcome.Result;
            case CommandType.Delete:
                return await AgentTaskTools.DeleteFile(_documents, call.Id, _token);
            case CommandType.Move:
                return await AgentTaskTools.MoveFile(_documents, call.Id, call.DirId, _token);
            case CommandType.Rename:
                var result = await AgentTaskTools.RenameDocument(_documents, call.Id, call.Text!, _token);

                if (result is OperationResult.PartialSuccess) {

                    CacheDocuments(clearRestoredEntries: false);

                    if (_cacheIncomplete)
                        throw new AgentTaskException(OperationResult.GeneralFailure);

                    return OperationResult.Ok;
                }

                return result;
            case CommandType.MakeDirectory:
                return await AgentTaskTools.CreateDirectory(_documents, call.DirId, call.Text!, _token);

            default:
                throw new InvalidOperationException($"Unexpected command type: {call.Type}");
        };
    }

    private async Task<StatesEnum> Decide() {

        // keep file text from closing the chat turn, no limit right now until we calculate context limits later across models and calculate fixed costs
        string file = (_readFile.Value ?? "").Replace("<|", "< |");

        string turn =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest<Uri>.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}\n" +
            $"FILE:\n" +
            $"{file}";

        _progress.Report(new(Status: "Thinking..."));

        var (modelPrompt, template) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Deciding,
            prompt: turn,
            enableThinking: true);

        string? grammar = template?
            .Replace("{files}", _documents.GetIds(GrammarType.Files))
            .Replace("{dirs}", _documents.GetIds(GrammarType.Dirs))
            .Replace("{items}", _documents.GetIds(GrammarType.Items));

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 256,
                grammar: grammar,
                token: _token,
                progress: _progress),
            rethrowAbort: true);

        if (outcome.Value is not { } reply)
            throw outcome.Result.ToException();

        var parsedCall = AgentTaskParser.Parse(reply);

        if (parsedCall is null) {

            _parseFailures++;
            _log += $"Call: {CommandType.Unknown}|Result: {OperationResult.ParsingFailure}|Reply: {reply}\n";
            return StatesEnum.Deciding;
        }

        _parseFailures = 0;
        _toolFailures = 0;

        if (parsedCall.Type is
            CommandType.Done or
            CommandType.Ask or
            CommandType.Answer)
            return CommandTypeToPhase(parsedCall.Type);

        _lastCall = parsedCall;
        return StatesEnum.Executing;
    }

    private async Task<StatesEnum> Execute() {

        if (_lastCall is null)
            return StatesEnum.Failed;

        if (_lastCall.Type is not CommandType.Read)
            _readFile = default;

        string? target = _lastCall.Id != 0
            ? _documents.GetPath(_lastCall.Id)
            : null;

        string? into = _lastCall.DirId != 0
            ? _documents.GetPath(_lastCall.DirId)
            : null;

        var toolResult = await PerformToolCall(_lastCall);

        var context = new List<string> {

            $"Call: {_lastCall.Type}",
            $"Result: {toolResult}"
        };

        if (target is not null)
            context.Add($"Target: {target}");

        if (_lastCall.Text is not null)
            context.Add($"Name: {_lastCall.Text}");

        if (into is not null)
            context.Add($"Into: {into}");

        _log += string.Join("|", context) + "\n";

        if (toolResult is not OperationResult.Ok)
            _toolFailures++;
        else {

            _parseFailures = 0;
            _toolFailures = 0;
        }

        _lastCall = null;
        return StatesEnum.Deciding;
    }

    private async Task<StatesEnum> Compose() {
        
        string turn =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest<Uri>.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}";

        var (modelPrompt, _) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Composing,
            prompt: turn,
            enableThinking: false);

        _progress.Report(new(Status: "Writing..."));

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 512,
                grammar: null,
                _token,
                _progress),
            rethrowAbort: true);

        if (outcome.Value is not { } reply)
            throw outcome.Result.ToException();

        _progress.Report(new(Output: reply.Trim()));
        return StatesEnum.Deciding;
    }

    private Task<StatesEnum> AwaitApproval()
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitClarification()
        => throw new NotImplementedException();

    private void Go(StatesEnum next)
        => _machine.TransitionState(_machine.GetState(next));

    private static StatesEnum CommandTypeToPhase(CommandType type)
        => type switch {

            CommandType.Done => StatesEnum.Done,
            CommandType.Ask => StatesEnum.AwaitingClarification,
            CommandType.Answer => StatesEnum.Composing,

            _ => throw new InvalidOperationException($"Unexpected command type: {type}")
        };
}
