
namespace LocalAgent.Core;

public enum CommandType {

    System,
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

    DecodingFailed,
    ContextOverflow,

    InvalidArguments,
    InvalidName,
    InvalidURI,
    ParsingFailure,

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

    UserDeclined,
    Cancelled,
    TimedOut,
    PartialSuccess,

    DirectoryNotEmpty,
    StorageFull,
    DatabaseFailure,
    OutOfMemory,
    IoError,
    GeneralFailure
}

