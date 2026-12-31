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
    private string _qa = "";
    private OperationOutcome<string?> _readFile;
    private bool _retry;
    private int _stillThinking;
    private int _parsingFailure;
    private string? _thinkContinuation;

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

    private void Go(StatesEnum next)
        => _machine.TransitionState(_machine.GetState(next));

    private string BuildTurn()
        => $"REQUEST:\n{_userPrompt}\n" +
           $"TREE{(_cacheIncomplete ? " (incomplete)" : string.Empty)}:\n{AgentDocumentManifest.GetDocumentManifest(_documents)}\n" +
           $"LOG:\n{_log}\n" +
           $"QA:\n{_qa}\n" +
           $"READ:\n{(_readFile.Value ?? "").Replace("<|", "< |")}";

    private void CacheDocuments(bool clearRestoredEntries) {

        _cacheIncomplete = false;

        var result = Guard.Run(() => {

            AgentTaskDocumentCacher.CacheEnumeratedDirectories(_documents, clearRestoredEntries);
            DebugLog.Transcript(Id, "CACHING", "OK", string.Empty);
            return OperationResult.Ok;
        });

        _cacheIncomplete = result is not OperationResult.Ok;

        if (_cacheIncomplete)
            DebugLog.Transcript(Id, "CACHING", "FAIL", result.ToString());
    }

    private async Task<OperationResult> PerformToolCall(AgentTaskCall call) {

        OperationResult result;

        switch (call.Type) {

            case CommandType.Read:
                var outcome = await AgentTaskTools.ReadFile(_documents, call.Id, _token);

                // Preserves data even if operation didn't complete successfully / interrupted read
                _readFile = outcome;
                return outcome.Result;
            case CommandType.Delete:
                result = await AgentTaskTools.DeleteDocument(_documents, call.Id, _token);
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
                throw new AgentTaskException(OperationResult.GeneralFailure);
        };

        if (result is OperationResult.PartialSuccess) {

            CacheDocuments(clearRestoredEntries: false);

            // Caching operation failed, critical failure
            if (_cacheIncomplete)
                throw new AgentTaskException(OperationResult.GeneralFailure);

            return OperationResult.Ok;
        }

        return result;
    }

    public async Task StartTask(CancellationToken token) {

        // Cache once at the beginning
        CacheDocuments(clearRestoredEntries: false);
        _machine.StartState(StatesEnum.Decide);
        _token = token;

        var result = await Guard.RunAsync(async () => {

            // Basic task loop
            while (Phase is not StatesEnum.Done) {

                token.ThrowIfCancellationRequested();

                StatesEnum next = Phase switch {

                    StatesEnum.Decide => await Decide(),
                    StatesEnum.Execute => await Execute(),
                    StatesEnum.Answer => await Answer(),
                    StatesEnum.Ask => await Ask(),
                    StatesEnum.Resolve => await Resolve(),
                    _ => throw new AgentTaskException(OperationResult.GeneralFailure)
                };
                
                if (_stillThinking >= 3 || _parsingFailure >= 3)
                    return OperationResult.TooManyThinkingAttempts;

                Go(next);
            }

            return OperationResult.Ok;

        }, _ => {

            // Implement finally logging eventually
        });

        if (result is OperationResult.Ok)
            return;

        if (result is OperationResult.Cancelled)
            throw new AgentTaskException(OperationResult.Cancelled);

        throw new AgentTaskException(result);
    }

    private async Task<StatesEnum> Ask() {

        string turn = BuildTurn();

        var (modelPrompt, grammar) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Ask,
            prompt: turn,
            enableThinking: false);

        DebugLog.Transcript(Id, "ASK", "MODEL PROMPT", modelPrompt);

        _progress.Report(new(Status: "Writing..."));

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0.3f + Random.Shared.NextSingle() * 0.4f,
                maxTokens: 96,
                grammar: null,
                _token,
                _progress));

        // Critical failure, this exits the task
        if (outcome.Value is not { } reply)
            throw outcome.Result.ToException();

        DebugLog.Transcript(Id, "ASK", "MODEL REPLY", reply);

        _progress.Report(new(Status: reply));

        string userResponse = await _app.PromptUserRequest(_token);
        DebugLog.Transcript(Id, "ASK", "USER-REPLY", userResponse);

        _qa += $"Q: {reply.Trim()}\nA: {userResponse.Replace("<|", "< |")}\n";

        return StatesEnum.Resolve;
    }

    private async Task<StatesEnum> Answer() {

        string turn = BuildTurn();

        var (modelPrompt, _) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Answer,
            prompt: turn,
            enableThinking: false);

        DebugLog.Transcript(Id, "ANSWER", "MODEL PROMPT", modelPrompt);

        _progress.Report(new(Status: "Writing..."));

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0.3f + Random.Shared.NextSingle() * 0.4f,
                maxTokens: 512,
                grammar: null,
                _token,
                _progress));

        // Critical failure, this exits the task
        if (outcome.Value is not { } reply)
            throw outcome.Result.ToException();

        DebugLog.Transcript(Id, "ANSWER", "MODEL REPLY", reply);

        _progress.Report(new(Output: reply.Trim()));

        // Terminal, task over
        return StatesEnum.Done;
    }

    private async Task<StatesEnum> Decide() {

        string turn = BuildTurn();

        float temperature = _retry
            ? 0.3f + Random.Shared.NextSingle() * 0.4f
            : 0f;

        _progress.Report(new(Status: "Thinking..."));

        // Thinking enabled for testing
        var (modelPrompt, grammar) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Decide,
            prompt: turn,
            enableThinking: true,
            _thinkContinuation);

        // Constrain tokens with grammar
        grammar = grammar?
            .Replace("{files}", _documents.GetIds(GrammarType.Files))
            .Replace("{dirs}", _documents.GetIds(GrammarType.Dirs))
            .Replace("{items}", _documents.GetIds(GrammarType.Items));

        DebugLog.Transcript(Id, "DECIDE", "MODEL PROMPT", modelPrompt);

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: temperature,
                maxTokens: 1024,
                grammar: grammar,
                token: _token,
                progress: _progress));

        // Critical failure, this exits the task
        if (outcome.Value is not { } reply)
            throw new AgentTaskException(outcome.Result);

        DebugLog.Transcript(Id, "DECIDE", "MODEL REPLY", reply);

        var parsedCall = AgentTaskParser.ParseDecide(
            reply: reply,
            thinking: true);

        if (parsedCall.Result is OperationResult.StillThinking) {

            _retry = true;
            _stillThinking++;
            _thinkContinuation += parsedCall.Value!.Text;
            return StatesEnum.Decide;
        }

        if (parsedCall.Value is null) {

            _retry = true;
            _parsingFailure++;
            return StatesEnum.Decide;
        }

        _retry = false;
        _stillThinking = 0;
        _parsingFailure = 0;
        _thinkContinuation = null;

        if (parsedCall.Value.Type is CommandType.Ask or CommandType.Answer)
            return (StatesEnum)parsedCall.Value.Type;

        // Start execution
        _lastCall = parsedCall.Value;
        return StatesEnum.Execute;
    }

    private async Task<StatesEnum> Execute() {

        // Critical failure
        if (_lastCall is null)
            throw new AgentTaskException(OperationResult.GeneralFailure); 

        // Read is only valid if it's the last call
        if (_lastCall.Type is not CommandType.Read)
            _readFile = default;

        // Build context
        string? target = _lastCall.Id != 0
            ? _documents.GetPath(_lastCall.Id)
            : null;

        string? into = _lastCall.DirId != 0
            ? _documents.GetPath(_lastCall.DirId)
            : null;

        var toolResult = await PerformToolCall(_lastCall);

        var context = new List<string> {

            $"CALL: {_lastCall.Type}",
            $"RESULT: {toolResult}"
        };

        if (target is not null)
            context.Add($"TARGET: {target}");

        if (_lastCall.Text is not null)
            context.Add($"NAME: {_lastCall.Text}");

        if (into is not null)
            context.Add($"INTO: {into}");

        var logContext = string.Join("|", context);

        DebugLog.Transcript(Id, "EXECUTE", "LOG CONTEXT", logContext);

        _log += logContext + "\n";

        // Mark retry for Decide so model doesn't make same decision
        if (toolResult is not OperationResult.Ok)
            _retry = true;
        else
            _retry = false;

        // Reset last call, restart cycle
        _lastCall = null;
        return StatesEnum.Decide;
    }

    private async Task<StatesEnum> Resolve() {

        var turn = BuildTurn();

        float temperature = _retry
            ? 0.3f + Random.Shared.NextSingle() * 0.4f
            : 0f;

        // Thinking enabled for testing
        var (modelPrompt, grammar) = ModelPrompts.GenerateModelMessage(
            state: StatesEnum.Resolve,
            prompt: turn,
            enableThinking: true,
            _thinkContinuation);

        DebugLog.Transcript(Id, "RESOLVE", "MODEL PROMPT", modelPrompt);

        var outcome = await Guard<string?>.RunAsync(
            () => _app.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: temperature,
                maxTokens: 1024,
                grammar: grammar,
                token: _token,
                progress: _progress));

        // Critical failure, this exits the task
        if (outcome.Value is not { } reply2)
            throw new AgentTaskException(outcome.Result);

        DebugLog.Transcript(Id, "RESOLVE", "MODEL REPLY", reply2);

        var parsedCall = AgentTaskParser.ParseAsk(
            reply: reply2,
            thinking: true);

        if (parsedCall.Result is OperationResult.StillThinking) {

            _retry = true;
            _stillThinking++;
            _thinkContinuation += parsedCall.Value!.Text;
            return StatesEnum.Resolve;
        }

        if (parsedCall.Value is null) {

            _retry = true;
            _parsingFailure++;
            return StatesEnum.Resolve;
        }

        _retry = false;
        _stillThinking = 0;
        _parsingFailure = 0;
        _thinkContinuation = null;

        // Clarification not provided, this exits the task
        if (parsedCall.Value.Type is CommandType.Cancel)
            throw new AgentTaskException(OperationResult.ClarificationNotProvided);

        return StatesEnum.Decide;
    }
}
