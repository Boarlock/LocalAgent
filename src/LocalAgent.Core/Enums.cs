
namespace LocalAgent.Core;

public enum CommandType {

    None,
    Ask,
    Answer,
    Continue,
    Cancel,
    MakeDirectory,
    Read,
    Rename,
    Move,
    Delete,
    Think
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
    MemoryNotSet = 4,
    NotificationPermissionNotGiven = 8
}

public enum RestoreType {

    Created,
    Rename,
    Moved,
    Delete
}

public enum StatesEnum {

    Ask,
    Answer,
    Resolve,
    Decide,
    Execute,
    Done
}

public enum OperationResult {

    Ok,
    NotStarted,
    InProgress,

    DecodingFailed,
    ContextOverflow,

    InvalidArguments,
    InvalidName,
    InvalidURI,
    ParsingFailure,

    NotLoaded,
    NotFound,
    AlreadyExists,
    NotAFile,
    NotADirectory,
    SameSourceAndDestination,
    DestinationInsideSource,
    CrossProviderMove,
    CannotModifyRoot,

    UnsupportedFormat,
    EncodingError,

    PermissionDenied,
    NotSupportedByProvider,
    ProviderUnavailable,

    ClarificationNotProvided,
    Cancelled,
    TimedOut,
    PartialSuccess,

    DirectoryNotEmpty,
    StorageFull,
    DatabaseFailure,
    OutOfMemory,
    IoError,
    GeneralFailure,
    InvalidData,
    ContentResolverUnavailable,
    MainActivityUnavailable,
    GrammarUnexpected,

    StillThinking,
    TooManyThinkingAttempts
}

