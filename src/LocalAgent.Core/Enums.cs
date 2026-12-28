
namespace LocalAgent.Core;

public enum CommandType {

    Unknown,
    Done,
    Ask,
    Answer,
    Read,
    Delete,
    Move,
    Rename,
    MakeDirectory
}

public enum GrammarType {

    Files,
    Dirs,
    Items
}

[Flags]
public enum InitializationStatus {

    Ok = 0,
    MissingSystemPrompt = 1,
    MissingPhasePrompt = 2,
    NotificationPermissionNotGiven = 4
}

public enum RestoreType {

    Created,
    Rename,
    Moved,
    Delete
}

public enum CycleEnum {

    AssemblingPrompt,
    Generating,
    Parsing
}

public enum StatesEnum {

    Deciding,              // model: context -> next call
    Executing,             // code: walks the call list
    Composing,             // model: free text
    AwaitingApproval,      // user: yes / no
    AwaitingClarification, // user: answers one question
    Done,
    Cancelled,
    Failed
}

public enum OperationResult {

    Ok,

    // LLamaSharp failures
    DecodingFailed,
    ContextOverflow,

    // Validation & bad calls (before anything runs)
    UnknownTool,            // tool name not in the allowed set
    InvalidArguments,       // missing / wrong-typed / malformed args
    InvalidName,            // illegal characters or empty name for create / rename
    InvalidURI,             // malformed or unsupported URI
    PathNotFound,           // path not in the cached index (also covers "never granted")
    PathNotAllowed,         // PathGuard rejected it (outside grants, traversal like "..")
    AmbiguousPath,          // matched more than one entry (e.g. dropped "(1)")
    ParsingFailure,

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
    Truncated,              // read ok, but cut to the budget

    // Access & provider
    PermissionDenied,       // SAF grant missing or revoked
    NotSupportedByProvider, // provider doesn't offer write / delete / move (COLUMN_FLAGS)
    ProviderUnavailable,    // cloud or remote provider offline / failed / not responding

    // User & run control
    UserDeclined,           // approval denied
    Cancelled,
    TimedOut,

    // Batch / follow-up
    PartialSuccess,         // TABLE or multi-item: some items failed (per-item results kept)
    VerificationFailed,     // tool returned success but the Verifying check disagrees

    // Storage, infrastructure & environment
    StorageFull,
    DatabaseFailure,        // local cache / database read or write failure
    OutOfMemory,
    IoError,                // other I/O failure with no better category
    GeneralFailure
}

