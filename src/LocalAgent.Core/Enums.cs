
namespace LocalAgent.Core;

public enum Cycle {

    Idle,
    AssemblingPrompt,
    Generating,
    Parsing
}

public enum StatesEnum {

    Planning,
    AwaitingClarification,
    AwaitingPlanApproval,
    Executing,
    Replanning,
    Synthesizing,
    Completing,
    Done,
    Cancelled,
    Failed
}

public enum SubStatesEnum {

    SelectingStep,
    ValidatingCall,
    AwaitingApproval,
    RunningTool,
    Verifying,
    RecordingResult,
    ApplyingTable,
}

public enum CacheResult {

    Ok,
    PermissionDenied,
    InvalidURI,
    Cancelled,
    DatabaseFailure,
    RemoteFailure,
    OutOfMemory,
    GeneralFailure
}

public enum ToolResult {

    Ok,

    // Call itself was bad (caught in ValidatingCall, before anything runs)
    UnknownTool,            // tool name not in the allowed set
    InvalidArguments,       // missing / wrong-typed / malformed args
    InvalidName,            // illegal characters or empty name for create / rename
    PathNotFound,           // path not in the cached index (also covers "never granted")
    PathNotAllowed,         // PathGuard rejected it (outside grants, traversal like "..")
    AmbiguousPath,          // matched more than one entry (e.g. dropped "(1)")

    // Target state (checked at run time)
    NotFound,               // was in the cache, gone now (stale cache)
    AlreadyExists,          // create / move / rename destination is taken
    NotAFile,               // read on a folder
    NotADirectory,          // list on a file
    DirectoryNotEmpty,      // delete on a non-empty folder without recursive
    SameSourceAndDestination,
    DestinationInsideSource,// moving a folder into itself
    CrossProviderMove,      // source and destination on different providers/roots; needs copy+delete

    // Content
    UnsupportedFormat,      // binary / image / PDF the read tool can't decode
    TooLarge,               // file over the read cap
    EncodingError,          // bytes aren't valid text in the expected encoding
    Truncated,              // read ok, but cut to the budget (see note)

    // Access
    PermissionDenied,       // SAF grant missing or revoked
    NotSupportedByProvider, // provider doesn't offer write / delete / move (COLUMN_FLAGS)
    ProviderUnavailable,    // cloud or remote provider offline / not responding
    StorageFull,

    // User and run control
    UserDeclined,           // approval denied
    Cancelled,
    TimedOut,

    // Batch / follow-up
    PartialSuccess,         // TABLE or multi-item: some items failed (per-item results kept)
    VerificationFailed,     // tool returned success but the Verifying check disagrees

    // Environment
    OutOfMemory,
    IoError,                // other I/O failure with no better category
    GeneralFailure
}
