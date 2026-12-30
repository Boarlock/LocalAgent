using System.Diagnostics;

namespace LocalAgent.App;

public sealed class AgentTask {

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;

    private readonly App _app;
    private readonly string _userPrompt;
    private readonly IProgress<AgentUpdate> _progress;
    private readonly AgentDocumentIndex _documents = new();
    private readonly Machine _machine = new();
    public StatesEnum Phase => (StatesEnum)_machine.CurrentState!.Key.Value;
    private bool _cacheIncomplete;
    private CancellationToken _token;

    private AgentTaskCall? _lastCall;
    private string _log = "";
    private OperationOutcome<string?> _readFile;

    public AgentTask(
        App app,
        string userPrompt,
        IProgress<AgentUpdate> progress) {

        _app = app;
        _userPrompt = userPrompt;
        _progress = progress;

        foreach (var state in Enum.GetValues<StatesEnum>())
            _machine.CreateState(state);
    }

    private void CacheDocuments(bool clearRestoredEntries) {

        _cacheIncomplete = false;

        try {

            AgentTaskDocumentCacher.CacheEnumeratedDirectories(_documents, clearRestoredEntries);
        }
        catch (System.Exception ex) when (ExceptionExtensions.IsAbort(ex)) {

            _cacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }
    }

    public async Task StartTask(CancellationToken token) {

        CacheDocuments(clearRestoredEntries: false);
        _machine.StartState(StatesEnum.Decide);
        _token = token;

        try {

            while (Phase is not StatesEnum.Done) {

                token.ThrowIfCancellationRequested();

                StatesEnum next = Phase switch {

                    StatesEnum.Decide => await Decide(),
                    StatesEnum.Execute => await Execute(),
                    StatesEnum.Answer => await Answer(),
                    StatesEnum.Ask => await Ask(),

                    StatesEnum.Cancel => throw new OperationCanceledException(),
                    StatesEnum.Fail => throw new InvalidOperationException(),
                    _ => throw new InvalidOperationException()
                };

                Go(next);
            }

            // Operation is done now, do stuff
        }
        // Machine blocks transitions when already in them so using Go here is fine
        catch (OperationCanceledException) {

            Go(StatesEnum.Cancel);
            throw;
        }
        catch {

            Go(StatesEnum.Fail);
            throw;
        }
        finally { /*report, audit log, clear Temp / Read(was Completing) */ }
    }

    private void Go(StatesEnum next)
        => _machine.TransitionState(_machine.GetState(next));

    private async Task<OperationResult> PerformToolCall(AgentTaskCall call) {

        OperationResult result;

        switch (call.Type) {

            case CommandType.Read:
                var outcome = await AgentTaskTools.ReadFile(_documents, call.Id, _token);

                // Preserves data even if operation didn't complete successfully / interrupted read
                if (outcome.Value is not null)
                    _readFile = outcome;

                return outcome.Result;
            case CommandType.Delete:
                result = await AgentTaskTools.DeleteFile(_documents, call.Id, _token);
                break;
            case CommandType.Move:
                result = await AgentTaskTools.MoveDocument(_documents, call.Id, call.DirId, _token);
                break;
            case CommandType.Rename:
                result = await AgentTaskTools.RenameDocument(_documents, call.Id, call.Text!, _token);
                break;
            case CommandType.MakeDirectory:
                result = await AgentTaskTools.CreateDirectory(_documents, call.DirId, call.Text!, _token);
                break;
            default:
                throw new InvalidOperationException($"Unexpected command type: {call.Type}");
        };

        if (result is OperationResult.PartialSuccess) {

            CacheDocuments(clearRestoredEntries: false);

            if (_cacheIncomplete)
                throw new AgentTaskException(OperationResult.GeneralFailure);

            return OperationResult.Ok;
        }

        return result;
    }

    private async Task<StatesEnum> Decide() {

        // keep file text from closing the chat turn, no limit right now until we calculate context limits later across models and calculate fixed costs
        string file = (_readFile.Value ?? "").Replace("<|", "< |");

        string turn =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}\n" +
            $"FILE:\n" +
            $"{file}";

        _progress.Report(new(Status: "Thinking..."));

        var (modelPrompt, template) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Decide,
            prompt: turn,
            enableThinking: false);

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

        var parsedCall = AgentTaskParser.ParseDecide(reply);

        if (parsedCall is null) {

            // Add logic for failures
            return StatesEnum.Decide;
        }

        if (parsedCall.Type is
            CommandType.Done or
            CommandType.Ask or
            CommandType.Answer)
            return (StatesEnum)parsedCall.Type;

        _lastCall = parsedCall;
        return StatesEnum.Execute;
    }

    private async Task<StatesEnum> Execute() {

        if (_lastCall is null)
            return StatesEnum.Fail;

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

        if (toolResult is not OperationResult.Ok) {

            // Add logic for failures
        }

        _lastCall = null;
        return StatesEnum.Decide;
    }

    private async Task<StatesEnum> Answer() {

        // keep file text from closing the chat turn, no limit right now until we calculate context limits later across models and calculate fixed costs
        string file = (_readFile.Value ?? "").Replace("<|", "< |");

        string final =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}\n" +
            $"FILE:\n" +
            $"{file}";

        var (modelPrompt, _) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Answer,
            prompt: final,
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

        return StatesEnum.Done;
    }

    private async Task<StatesEnum> Ask() {

        // keep file text from closing the chat turn, no limit right now until we calculate context limits later across models and calculate fixed costs
        string file = (_readFile.Value ?? "").Replace("<|", "< |");

        string qa =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}\n" +
            $"FILE:\n" +
            $"{file}";

        var (modelPrompt, grammar) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Ask,
            prompt: qa,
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

        _progress.Report(new(Status: reply));

        string? userResponse = await _app.PromptUserRequest();

        if (userResponse is null)
            return StatesEnum.Cancel;

        qa =
            $"REQUEST:\n" +
            $"{_userPrompt}\n" +
            $"TREE:\n" +
            $"{AgentDocumentManifest.GetDocumentManifest(_documents, _cacheIncomplete)}\n" +
            $"LOG:\n" +
            $"{_log}\n" +
            $"QA:\n" +
            $"{userResponse}\n" +
            $"FILE:\n" +
            $"{file}";

        (modelPrompt, grammar) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Resolve,
            prompt: qa,
            enableThinking: false);

        outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 256,
                grammar: grammar,
                token: _token,
                progress: _progress),
            rethrowAbort: true);

        if (outcome.Value is not { } reply2)
            throw outcome.Result.ToException();

        var parsedCall = AgentTaskParser.ParseAsk(reply);

        if (parsedCall is null || parsedCall.Type is CommandType.Cancel)
            return StatesEnum.Cancel;

        return StatesEnum.Decide;
    }
}
