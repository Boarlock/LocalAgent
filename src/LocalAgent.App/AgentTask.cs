using LLama.Exceptions;
using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text;

namespace LocalAgent.App;

public readonly record struct OperationOutcome<T>(OperationResult Result, T? Value);
public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public sealed class AgentTask {

    public App App { get; }

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new();
    public ModelEntry ModelInfo { get; }

    public AgentDocumentIndex Documents { get; } = new();
    public AgentTaskDocumentCacher Cacher { get; }
    public AgentTaskTools Tools { get; }

    public bool CachedDocs { get; private set; }
    public bool CacheIncomplete { get; private set; }

    public const string DirectoryType = "directory";
    public readonly string UserPrompt;

    private StatesEnum Phase
        => (StatesEnum)Machine.CurrentState!.Key.Value;
    private CancellationToken Token;

    public AgentTask(
        App app,
        ModelEntry modelInfo,
        string userPrompt) {

        App = app;
        ModelInfo = modelInfo;
        Cacher = new(Documents);
        Tools = new(Documents, app.TempDir);

        UserPrompt = userPrompt;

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

            return new(GetOperationResult(ex), default);
        }
    }

    public static OperationResult GuardResult(
        Func<OperationResult> work,
        bool rethrowAbort = false) {

        try { return work(); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return GetOperationResult(ex);
        }
    }

    public static async Task<OperationOutcome<T>> GuardAsync<T>(
        Func<Task<T>> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, await work()); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return new(GetOperationResult(ex), default);
        }
    }

    public static async Task<OperationResult> GuardResultAsync(
        Func<Task<OperationResult>> work,
        bool rethrowAbort = false) {

        try { return await work(); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return GetOperationResult(ex);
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

                    StatesEnum.Deciding => await Decide(token),
                    StatesEnum.Executing => await Execute(token),
                    StatesEnum.Composing => await Compose(token),
                    StatesEnum.AwaitingApproval => await AwaitApproval(token),
                    StatesEnum.AwaitingClarification => await AwaitClarification(token),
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

    public async Task<OperationOutcome<string>> PromptModel(bool errorRetry) {

        bool think = Phase is StatesEnum.Deciding && ModelInfo.Profile.ThinkOnDecide;

        string modelPrompt = ModelPrompts.GenerateModelMessage(
            machine: Machine,
            userPrompt: UserPrompt,
            enableThinking: think,
            errorRetry: errorRetry);

        return await GuardAsync<string>(async () => {

            return await App.PromptModelRequest(
                modelPrompt: modelPrompt,
                temperature: 0f,
                maxTokens: 0,
                token: Token);
        });
    }

    private Task<StatesEnum> Decide(CancellationToken token)
        => throw new NotImplementedException();

    private Task<StatesEnum> Execute(CancellationToken token)
        => throw new NotImplementedException();

    private Task<StatesEnum> Compose(CancellationToken token)
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitApproval(CancellationToken token)
        => throw new NotImplementedException();

    private Task<StatesEnum> AwaitClarification(CancellationToken token)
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

    public static OperationResult GetOperationResult(System.Exception ex)
        => ex switch {

        // LLamaSharp errors
        LLama.Exceptions.LLamaDecodeError
            => OperationResult.DecodingFailed,
        LLama.Exceptions.ContextOverflowException
            => OperationResult.ContextOverflow,

        // Access & permissions
        System.Security.SecurityException or
        Java.Lang.SecurityException or
        System.UnauthorizedAccessException
            => OperationResult.PermissionDenied,

        Java.Lang.UnsupportedOperationException or
        System.NotSupportedException
            => OperationResult.NotSupportedByProvider,

        // Validation & bad arguments / URIs
        Java.Lang.IllegalArgumentException or
        System.UriFormatException or
        Android.Net.ParseException
            => OperationResult.InvalidURI,

        System.ArgumentException
            => OperationResult.InvalidArguments,

        // Target state / missing files
        Java.IO.FileNotFoundException or
        System.IO.FileNotFoundException or
        System.IO.DirectoryNotFoundException
            => OperationResult.NotFound,

        // Content & encoding
        System.Text.DecoderFallbackException or
        Java.Nio.Charset.CharacterCodingException
            => OperationResult.EncodingError,

        // User & run control
        System.OperationCanceledException or
        Android.OS.OperationCanceledException or
        Java.Util.Concurrent.CancellationException
            => OperationResult.Cancelled,

        System.TimeoutException or
        Java.Util.Concurrent.TimeoutException
            => OperationResult.TimedOut,

        // Provider / remote / IPC
        Android.OS.RemoteException or // also covers DeadObjectException / TransactionTooLargeException
        Android.Database.StaleDataException or
        Java.Lang.IllegalStateException
            => OperationResult.ProviderUnavailable,

        // Database & cache
        Android.Database.SQLException
            => OperationResult.DatabaseFailure,

        // Storage & memory
        System.OutOfMemoryException or
        Java.Lang.OutOfMemoryError
            => OperationResult.OutOfMemory,

        // Specific POSIX/errno failures (must come before general IOException)
        Android.Systems.ErrnoException errnoEx
            => errnoEx.Errno switch {

            var e when e == Android.Systems.OsConstants.Enospc ||
                       e == Android.Systems.OsConstants.Edquot
                => OperationResult.StorageFull,

            var e when e == Android.Systems.OsConstants.Eacces ||
                       e == Android.Systems.OsConstants.Eperm
                => OperationResult.PermissionDenied,

            var e when e == Android.Systems.OsConstants.Enoent
                => OperationResult.NotFound,

            var e when e == Android.Systems.OsConstants.Eexist
                => OperationResult.AlreadyExists,

            var e when e == Android.Systems.OsConstants.Eisdir
                => OperationResult.NotAFile,

            var e when e == Android.Systems.OsConstants.Enotdir
                => OperationResult.NotADirectory,

            var e when e == Android.Systems.OsConstants.Enotempty
                => OperationResult.DirectoryNotEmpty,

            var e when e == Android.Systems.OsConstants.Exdev
                => OperationResult.CrossProviderMove,

            var e when e == Android.Systems.OsConstants.Enametoolong
                => OperationResult.InvalidName,

            _ => OperationResult.IoError
        },

        // General I/O (keep after specific subclasses like FileNotFoundException)
        Java.IO.IOException or
        System.IO.IOException
            => OperationResult.IoError,

        _ => OperationResult.GeneralFailure
    };
}
