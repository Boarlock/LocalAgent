using LocalAgent.StateMachine;
using System.Diagnostics;
using System.Text;

namespace LocalAgent.App;

public readonly record struct OperationOutcome<T>(OperationResult Result, T? Value);
public readonly record struct SubstateKey(EnumKey Key, EnumKey Parent);

public sealed class AgentTask {

    public Guid Id { get; } = Guid.NewGuid();
    public DateTimeOffset TimeStarted { get; } = DateTimeOffset.UtcNow;
    public Machine Machine { get; } = new(); // one StateMachine instance per task

    public AgentTaskDocumentCacher Cacher { get; }
    public AgentTaskTools Tools { get; }

    public Dictionary<EnumKey, State> States { get; } = [];
    public Dictionary<SubstateKey, SubState> SubStates { get; } = [];

    public AgentDocumentIndex Documents { get; } = new();

    public bool CachedDocs { get; private set; }
    public bool CacheIncomplete { get; private set; }

    public const string DirectoryType = "directory";
    public readonly string UserPrompt;

    public AgentTask(string tempDir, string userPrompt) {

        Cacher = new(Documents);
        Tools = new(Documents, tempDir);

        UserPrompt = userPrompt;

        // Planning
        (State planning, EnumKey planningKey) = AddState(Core.StatesEnum.Planning);
        AddSubState(planning, planningKey, CycleEnum.Idle);
        AddSubState(planning, planningKey, CycleEnum.AssemblingPrompt);
        AddSubState(planning, planningKey, CycleEnum.Generating);
        AddSubState(planning, planningKey, CycleEnum.Parsing);

        AddState(Core.StatesEnum.AwaitingClarification); // optional; capped
        AddState(Core.StatesEnum.AwaitingPlanApproval); // only if plan contains writes/deletes/network-send

        // Executing
        (State executing, EnumKey executingKey) = AddState(Core.StatesEnum.Executing);
        AddSubState(executing, executingKey, CycleEnum.Idle);
        AddSubState(executing, executingKey, Core.SubStatesEnum.SelectingStep);
        AddSubState(executing, executingKey, CycleEnum.AssemblingPrompt);
        AddSubState(executing, executingKey, CycleEnum.Generating);
        AddSubState(executing, executingKey, CycleEnum.Parsing);
        AddSubState(executing, executingKey, Core.SubStatesEnum.ValidatingCall);
        AddSubState(executing, executingKey, Core.SubStatesEnum.AwaitingApproval);
        AddSubState(executing, executingKey, Core.SubStatesEnum.RunningTool);
        AddSubState(executing, executingKey, Core.SubStatesEnum.Verifying);
        AddSubState(executing, executingKey, Core.SubStatesEnum.RecordingResult);
        AddSubState(executing, executingKey, Core.SubStatesEnum.ApplyingTable); // TABLE steps: batch approve, then loop in code

        // Replanning
        (State replanning, EnumKey replanningKey) = AddState(Core.StatesEnum.Replanning);
        AddSubState(replanning, replanningKey, CycleEnum.Idle);
        AddSubState(replanning, replanningKey, CycleEnum.AssemblingPrompt);
        AddSubState(replanning, replanningKey, CycleEnum.Generating);
        AddSubState(replanning, replanningKey, CycleEnum.Parsing);

        // Synthesizing
        (State synthesizing, EnumKey synthesizingKey) = AddState(Core.StatesEnum.Synthesizing);
        AddSubState(synthesizing, synthesizingKey, CycleEnum.Idle);
        AddSubState(synthesizing, synthesizingKey, CycleEnum.AssemblingPrompt);
        AddSubState(synthesizing, synthesizingKey, CycleEnum.Generating);
        AddSubState(synthesizing, synthesizingKey, CycleEnum.Parsing);

        AddState(Core.StatesEnum.Completing); // audit log, memory file, discard context
        AddState(Core.StatesEnum.Done);
        AddState(Core.StatesEnum.Cancelled);
        AddState(Core.StatesEnum.Failed);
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

    // Cancellation and out-of-memory. A caller walking many items (the cache walk) passes
    // rethrowAbort so these stop the whole walk instead of becoming one item's result.
    public static bool IsAbort(System.Exception ex)
        => ex is System.OutOfMemoryException
            or Java.Lang.OutOfMemoryError
            or System.OperationCanceledException
            or Android.OS.OperationCanceledException
            or Java.Util.Concurrent.CancellationException;

    // Work that produces a value: Ok + value, or the mapped failure + default.
    public static OperationOutcome<T> Guard<T>(
        Func<T> work,
        bool rethrowAbort = false) {

        try { return new(OperationResult.Ok, work()); }
        catch (System.Exception ex) when (!(rethrowAbort && IsAbort(ex))) {

            return new(GetOperationResult(ex), default);
        }
    }

    // Work that decides its own soft result (e.g. "cursor was null" -> ProviderUnavailable),
    // and only throws for real exceptions, which are mapped here.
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

        Machine.StartState(StatesEnum.Planning);
        Machine.CurrentState!.StartState(CycleEnum.AssemblingPrompt);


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

    private (State, EnumKey) AddState(StatesEnum stateEnum) {

        State state = Machine.CreateState(stateEnum);
        EnumKey stateKey = EnumKey.Create(stateEnum);
        States.Add(stateKey, state);
        return (state, stateKey);
    }

    private (SubState, SubstateKey) AddSubState<TKey>(
        State parent,
        EnumKey parentKey,
        TKey subEnum)
        where TKey : struct, Enum {

        SubState sub = parent.CreateState(subEnum);
        SubstateKey subKey = new(EnumKey.Create(subEnum), parentKey);
        SubStates.Add(subKey, sub);
        return (sub, subKey);
    }

    public static OperationResult GetOperationResult(System.Exception ex)
        => ex switch {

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
