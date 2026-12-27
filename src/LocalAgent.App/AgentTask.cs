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
    public string ModelReply { get; private set; }

    public const string DirectoryType = "directory";

    private StatesEnum Phase => (StatesEnum)Machine.CurrentState!.Key.Value;
    private CancellationToken Token;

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

    public void CacheDocuments(bool clearRestoredEntries) {

        CachedDocs = false;
        CacheIncomplete = false;

        try {

            Cacher.CacheEnumeratedDirectories(clearRestoredEntries);
        }
        catch (System.Exception ex) when (IsAbort(ex)) {

            CacheIncomplete = true;
            Debug.WriteLine($"Document caching aborted: {ex}");
        }

        CachedDocs = true;
    }

    public string GetDocumentManifest() {

        StringBuilder sb = new();

        sb.AppendLine(CacheIncomplete
            ? "FILESYSTEM|incomplete"
            : "FILESYSTEM");

        foreach (AgentDocument root in Documents.Roots) {

            AppendManifest(sb, root);
        }

        return sb.ToString();
    }

    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
            or Java.Lang.OutOfMemoryError
            or System.OperationCanceledException
            or Android.OS.OperationCanceledException
            or Java.Util.Concurrent.CancellationException;

    public static OperationOutcome<T> Guard<T>(
        Func<T> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, work()); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return new(ex.GetOperationResult(), default);
        }
    }

    public static OperationResult GuardResult(
        Func<OperationResult> work,
        bool rethrowAbort = false) {

        try { return work(); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return ex.GetOperationResult();
        }
    }

    public static async Task<OperationOutcome<T>> GuardAsync<T>(
        Func<Task<T>> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, await work()); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return new(ex.GetOperationResult(), default);
        }
    }

    public static async Task<OperationResult> GuardResultAsync(
        Func<Task<OperationResult>> work,
        bool rethrowAbort = false) {

        try { return await work(); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return ex.GetOperationResult();
        }
    }

    public async Task StartTask(CancellationToken token) {

        Machine.StartState(StatesEnum.Deciding);
        Token = token;

        try {

            while (Phase is not (
                StatesEnum.Done or
                StatesEnum.Failed or
                StatesEnum.Cancelled)) {

                token.ThrowIfCancellationRequested();

                StatesEnum next = Phase switch {

                    StatesEnum.Deciding => await Decide(),
                    StatesEnum.Executing => await Execute(),
                    StatesEnum.Composing => await Compose(),
                    StatesEnum.AwaitingApproval => await AwaitApproval(),
                    StatesEnum.AwaitingClarification => await AwaitClarification(),
                    _ => throw new InvalidOperationException()
                };

                Go(next);
            }
        }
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

    public async Task<OperationOutcome<string?>> PromptModel(bool errorRetry) {

        bool think = Phase is StatesEnum.Deciding && ModelInfo.Profile.ThinkOnDecide;

        Progress.Report(new(Status: think ? "Thinking..." : "Working..."));
        Step(CycleEnum.AssemblingPrompt);   // must come before GenerateModelMessage

        string modelPrompt = ModelPrompts.GenerateModelMessage(
            machine: Machine,
            userPrompt: UserPrompt,
            enableThinking: think,
            errorRetry: errorRetry);

        Step(CycleEnum.Generating);

        return await GuardAsync<string?>(
            () => App.PromptModelRequest(
                modelPrompt,
                temperature: 0f,
                maxTokens: 256,
                token: Token,
                progress: Progress),
            rethrowAbort: true);
    }

    private async Task<StatesEnum> Decide() {

        var result = await PromptModel(false);

        if (result.Value is not { } reply)
            return BadOperationResultToPhase(result.Result);

        ModelReply = reply;
    }

    private Task<StatesEnum> Execute()
        => throw new NotImplementedException();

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
        AgentDocument parent) {

        bool notOk = parent.Result is not OperationResult.Ok;

        string type = notOk
            ? $"error:{parent.Result}"
            : parent.Type is DirectoryType
                ? "dir"
                : "file";

        sb.AppendLine($"{parent.Id}|{parent.Path}|{type}");

        if (notOk || parent.Type is not DirectoryType)
            return;

        if (!Documents.ChildrenByParentId.TryGetValue(parent.Id, out var children))
            return;

        foreach (int childId in children) {

            if (!Documents.DocumentById.TryGetValue(childId, out var doc))
                continue;

            AppendManifest(sb, doc);
        }
    }

    private static StatesEnum BadOperationResultToPhase(OperationResult result)
        => result switch {

            OperationResult.Cancelled => StatesEnum.Cancelled,
            _ => StatesEnum.Failed
    };
}
